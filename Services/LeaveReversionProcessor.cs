using Microsoft.EntityFrameworkCore;
using OBManagementAPI.Models;

namespace OBManagementAPI.Services
{
    public class LeaveReversionResult
    {
        public int FloorsRestored { get; set; }
        public int SubstitutesRemoved { get; set; }
        public int TasksReturned { get; set; }
    }

    /// <summary>
    /// Restores office boys to their own floor assignments when a leave ends or is
    /// ended early, and repairs assignments left behind when leave data disappears.
    /// Used by <see cref="LeaveReversionService"/> (background) and by the
    /// supervisor "mark returned" endpoint, so both paths behave identically.
    /// </summary>
    public class LeaveReversionProcessor
    {
        private readonly ObmanagementContext _context;
        private readonly ILogger<LeaveReversionProcessor> _logger;

        public LeaveReversionProcessor(
            ObmanagementContext context,
            ILogger<LeaveReversionProcessor> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// One maintenance pass: return office boys whose leave is over, then repair
        /// assignments whose leave row no longer exists.
        /// </summary>
        public async Task<int> ProcessAsync(CancellationToken cancellationToken = default)
        {
            var today = DateTime.Today;
            var reverted = await RevertExpiredLeavesAsync(today, cancellationToken);
            var repaired = await RepairStrandedAssignmentsAsync(today, cancellationToken);
            return reverted + repaired;
        }

        private async Task<int> RevertExpiredLeavesAsync(DateTime today, CancellationToken cancellationToken)
        {
            var expiredLeaveIds = await _context.LeaveRequests
                .AsNoTracking()
                .Where(leave => leave.Status == "Approved"
                    && leave.EndDate.Date < today
                    && leave.ReturnedAt == null)
                .Select(leave => leave.Id)
                .ToListAsync(cancellationToken);

            var reverted = 0;

            foreach (var leaveId in expiredLeaveIds)
            {
                try
                {
                    var leave = await _context.LeaveRequests.FirstOrDefaultAsync(request =>
                        request.Id == leaveId
                        && request.Status == "Approved"
                        && request.EndDate.Date < today
                        && request.ReturnedAt == null,
                        cancellationToken);

                    if (leave == null)
                        continue;

                    await RevertLeaveAsync(leave, cancellationToken);
                    await _context.SaveChangesAsync(cancellationToken);
                    reverted++;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _context.ChangeTracker.Clear();
                    _logger.LogError(exception, "Failed to revert assignments for leave request {LeaveId}", leaveId);
                }
            }

            return reverted;
        }

        /// <summary>
        /// Puts every floor of the absent office boy back to Active, removes the
        /// substitute assignment rows and returns any open tasks that were moved
        /// to the substitute. Caller is responsible for saving changes, except in
        /// the background pass which saves per leave.
        /// </summary>
        public async Task<LeaveReversionResult> RevertLeaveAsync(
            LeaveRequest leave,
            CancellationToken cancellationToken = default)
        {
            var result = new LeaveReversionResult();

            // All floors this office boy was released from. The original rows are
            // kept with Status = "OnLeave" precisely so this can be restored.
            var originalAssignments = await _context.OfficeBoyAssignedFloors
                .Where(assignment => assignment.OfficeBoyAccountId == leave.OfficeBoyAccountId
                    && assignment.Status == "OnLeave")
                .ToListAsync(cancellationToken);

            // Leaves created before the multi-floor change only stored one id.
            if (originalAssignments.Count == 0 && leave.OriginalAssignmentId.HasValue)
            {
                var legacyOriginal = await _context.OfficeBoyAssignedFloors
                    .FirstOrDefaultAsync(assignment => assignment.Id == leave.OriginalAssignmentId.Value, cancellationToken);

                if (legacyOriginal != null)
                    originalAssignments.Add(legacyOriginal);
            }

            var substituteAssignments = await _context.OfficeBoyAssignedFloors
                .Where(assignment => assignment.LeaveRequestId == leave.Id)
                .ToListAsync(cancellationToken);

            if (substituteAssignments.Count == 0 && leave.SubstituteAssignmentId.HasValue)
            {
                var legacySubstitute = await _context.OfficeBoyAssignedFloors
                    .FirstOrDefaultAsync(assignment => assignment.Id == leave.SubstituteAssignmentId.Value, cancellationToken);

                if (legacySubstitute != null)
                    substituteAssignments.Add(legacySubstitute);
            }

            foreach (var substitute in substituteAssignments)
                _context.OfficeBoyAssignedFloors.Remove(substitute);

            result.SubstitutesRemoved = substituteAssignments.Count;

            foreach (var original in originalAssignments)
            {
                if (original.Status != "OnLeave")
                    continue;

                original.Status = "Active";
                result.FloorsRestored++;
            }

            // Move this office boy's temporarily transferred open tasks back.
            var transferredTasks = await _context.Tasks
                .Where(task => task.OriginalOfficeBoyAccountId == leave.OfficeBoyAccountId
                    && (task.Status == "Pending" || task.Status == "In Progress"))
                .ToListAsync(cancellationToken);

            foreach (var task in transferredTasks)
            {
                task.OfficeBoyAccountId = leave.OfficeBoyAccountId;
                task.OriginalOfficeBoyAccountId = null;
                task.UpdatedAt = DateTime.Now;
            }

            result.TasksReturned = transferredTasks.Count;

            leave.ReturnedAt ??= DateTime.Now;

            return result;
        }

        /// <summary>
        /// Safety net for assignments stuck on "OnLeave" with no current leave to
        /// belong to (deleted leave rows, interrupted approvals, legacy data).
        /// Without this the office boy disappears from the floor/task routing.
        /// </summary>
        private async Task<int> RepairStrandedAssignmentsAsync(DateTime today, CancellationToken cancellationToken)
        {
            var officeBoysOnActiveLeave = await _context.LeaveRequests
                .Where(leave => leave.Status == "Approved"
                    && leave.ReturnedAt == null
                    && leave.EndDate.Date >= today)
                .Select(leave => leave.OfficeBoyAccountId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var stranded = await _context.OfficeBoyAssignedFloors
                .Where(assignment => assignment.Status == "OnLeave"
                    && !officeBoysOnActiveLeave.Contains(assignment.OfficeBoyAccountId))
                .ToListAsync(cancellationToken);

            if (stranded.Count == 0)
                return 0;

            // Substitute rows that still point at a leave which is finished or gone.
            var orphanSubstitutes = await _context.OfficeBoyAssignedFloors
                .Where(assignment => assignment.LeaveRequestId != null
                    && !_context.LeaveRequests.Any(leave => leave.Id == assignment.LeaveRequestId
                        && leave.Status == "Approved"
                        && leave.ReturnedAt == null
                        && leave.EndDate.Date >= today))
                .ToListAsync(cancellationToken);

            foreach (var substitute in orphanSubstitutes)
                _context.OfficeBoyAssignedFloors.Remove(substitute);

            foreach (var assignment in stranded)
                assignment.Status = "Active";

            var strandedOfficeBoyIds = stranded
                .Select(assignment => assignment.OfficeBoyAccountId)
                .Distinct()
                .ToList();

            var transferredTasks = await _context.Tasks
                .Where(task => task.OriginalOfficeBoyAccountId != null
                    && strandedOfficeBoyIds.Contains(task.OriginalOfficeBoyAccountId.Value)
                    && (task.Status == "Pending" || task.Status == "In Progress"))
                .ToListAsync(cancellationToken);

            foreach (var task in transferredTasks)
            {
                task.OfficeBoyAccountId = task.OriginalOfficeBoyAccountId!.Value;
                task.OriginalOfficeBoyAccountId = null;
                task.UpdatedAt = DateTime.Now;
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogWarning(
                "Repaired {AssignmentCount} stranded OnLeave assignment(s) and {SubstituteCount} orphan substitute assignment(s)",
                stranded.Count,
                orphanSubstitutes.Count);

            return stranded.Count;
        }
    }
}
