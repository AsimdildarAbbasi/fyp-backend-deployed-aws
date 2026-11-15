using System;
using System.Collections.Generic;

namespace OBManagementAPI.Models;

public partial class OfficeBoyAssignedFloor
{
    public int Id { get; set; }

    public int FloorId { get; set; }

    public int OfficeId { get; set; }

    public int OfficeBoyAccountId { get; set; }

    public string? Status { get; set; }

    // Set only on the temporary substitute rows created when a leave is approved.
    // The absent office boy keeps his own row (Status = "OnLeave"), so his floor
    // and office are preserved and can be restored when he comes back.
    public int? LeaveRequestId { get; set; }

    public virtual BuildingFloor Floor { get; set; } = null!;

    public virtual Office Office { get; set; } = null!;

    public virtual Account OfficeBoyAccount { get; set; } = null!;

    public virtual LeaveRequest? LeaveRequest { get; set; }
}
