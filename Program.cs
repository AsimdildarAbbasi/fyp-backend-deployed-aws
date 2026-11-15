using Microsoft.EntityFrameworkCore;
using OBManagementAPI.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ObmanagementContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddHostedService<OBManagementAPI.Services.LeaveReversionService>();
builder.Services.AddScoped<OBManagementAPI.Services.LeaveReversionProcessor>();
builder.Services.AddScoped<OBManagementAPI.Services.NotificationService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ✅ ADD THIS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend",
        policy =>
        {
            policy.WithOrigins("http://localhost:3000", "http://127.0.0.1:3000")
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials(); // Optional: often helps with CORS issues on local
        });
});

var app = builder.Build();

var webRootPath = app.Environment.WebRootPath
    ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var taskFilesPath = builder.Configuration["Uploads:TaskFilesPath"] ?? "uploads/tasks";
Directory.CreateDirectory(Path.Combine(webRootPath, taskFilesPath.Replace('/', Path.DirectorySeparatorChar)));

// Serve uploaded task attachments (wwwroot/uploads/...).
app.UseStaticFiles();

// Force Swagger to open regardless of Environment mode so we can test it
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "BIIT OBMS API v1");
    c.RoutePrefix = string.Empty; // This makes Swagger load directly at http://localhost:5077/
});
// Disable HTTPS redirection in development to avoid local CORS/SSL trust issues
// app.UseHttpsRedirection();

// ✅ ADD THIS (ORDER MATTERS)
app.UseCors("AllowFrontend");

app.UseAuthorization();

app.MapControllers();

app.Run();