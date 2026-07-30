global using Demo.Models;
global using Demo;
global using Demo.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddSqlServer<DB>($@"
    Data Source=(LocalDB)\MSSQLLocalDB;
    AttachDbFilename={builder.Environment.ContentRootPath}\DB.mdf;
");
builder.Services.AddScoped<Helper>();
builder.Services.AddSingleton<SmsService>();
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = "Cookies";
    options.DefaultSignInScheme = "Cookies";
    options.DefaultChallengeScheme = "Cookies";
})
.AddCookie("Cookies", options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
    // In Development allow HTTP for local testing; in Production force HTTPS
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.HttpOnly = true;
});

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSession();
builder.Services.AddSignalR();

var app = builder.Build();

// Apply pending EF Core migrations then seed
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var db = services.GetRequiredService<DB>();

        // Ensure Users.IsBanned exists to avoid runtime errors if migrations were not applied
        db.Database.ExecuteSqlRaw(@"
IF NOT EXISTS (SELECT 1 FROM sys.columns 
    WHERE Name = N'IsBanned' AND Object_ID = Object_ID(N'Users'))
BEGIN
    ALTER TABLE [Users] ADD [IsBanned] bit NOT NULL CONSTRAINT DF_Users_IsBanned DEFAULT 0;
END");

        // Fix Resume FK (remove shadow column JobSeekerEmail1 if present and bind FK to Users.Email)
        db.Database.ExecuteSqlRaw(@"
IF EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'JobSeekerEmail1' AND Object_ID = Object_ID(N'Resumes'))
BEGIN
    DECLARE @fk nvarchar(200);
    SELECT TOP 1 @fk = fk.name
    FROM sys.foreign_keys fk
    WHERE fk.parent_object_id = OBJECT_ID(N'Resumes');
    IF @fk IS NOT NULL EXEC('ALTER TABLE [Resumes] DROP CONSTRAINT [' + @fk + ']');

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Resumes_JobSeekerEmail1' AND object_id = OBJECT_ID(N'Resumes'))
        DROP INDEX [IX_Resumes_JobSeekerEmail1] ON [Resumes];

    ALTER TABLE [Resumes] DROP COLUMN [JobSeekerEmail1];
END

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Resumes_Users_JobSeekerEmail')
BEGIN
    ALTER TABLE [Resumes] WITH CHECK
    ADD CONSTRAINT [FK_Resumes_Users_JobSeekerEmail]
        FOREIGN KEY([JobSeekerEmail]) REFERENCES [Users]([Email]) ON DELETE CASCADE;
END");

        // Ensure ChatHides table exists for "delete for me"
        db.Database.ExecuteSqlRaw(@"
IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='ChatHides' AND xtype='U')
BEGIN
    CREATE TABLE [ChatHides] (
        [Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [MessageId] int NOT NULL,
        [UserEmail] nvarchar(100) NOT NULL,
    );
    CREATE UNIQUE INDEX [IX_ChatHides_MessageId_UserEmail] ON [ChatHides]([MessageId], [UserEmail]);
END");

        // Apply any pending EF migrations (may no-op if snapshot not updated)
        try { db.Database.Migrate(); } catch { /* ignore pending model changes */ }

        // Seed after schema is ensured
        SeedData.Initialize(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred applying migrations/seeding the DB.");
    }
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRequestLocalization("en-MY");
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapDefaultControllerRoute();
app.MapHub<ChatHub>("/hubs/chat");
app.Run();
