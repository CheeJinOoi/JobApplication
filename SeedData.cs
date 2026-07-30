using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace Demo;

public static class SeedData
{
    public static void Initialize(IServiceProvider serviceProvider)
    {
        using var context = new DB(serviceProvider.GetRequiredService<DbContextOptions<DB>>());

        // Ensure default admin exists
        var adminEmail = "admin@local";
        if (!context.Admins.Any(a => a.Email == adminEmail))
        {
            var ph = new PasswordHasher<object>();
            context.Admins.Add(new Admin
            {
                Email = adminEmail,
                Name = "Super Admin",
                Hash = ph.HashPassword(0, "Password123")
            });
            context.SaveChanges();
        }

        // Ensure default employer exists
        var employerEmail = "employer@local";
        if (!context.Employers.Any(e => e.Email == employerEmail))
        {
            var ph = new PasswordHasher<object>();
            context.Employers.Add(new Employer
            {
                Email = employerEmail,
                Name = "Demo Employer",
                Hash = ph.HashPassword(0, "Password123")
            });
            context.SaveChanges();
        }

        // Seed Jobs if none
        if (!context.Jobs.Any())
        {
            string jobsPath = Path.Combine(Directory.GetCurrentDirectory(), "Data", "Jobs.txt");
            if (File.Exists(jobsPath))
            {
                var lines = File.ReadAllLines(jobsPath);
                foreach (var line in lines)
                {
                    var fields = line.Split('\t');
                    if (fields.Length >= 5)
                    {
                        context.Jobs.Add(new Job
                        {
                            Id = fields[0],
                            Title = fields[1],
                            Description = fields[2],
                            Salary = decimal.Parse(fields[3], CultureInfo.InvariantCulture),
                            ImageURL = fields[4],
                            EmployerEmail = employerEmail,
                            Status = "active",
                            Location = "Kuala Lumpur",
                            Type = "Full-time",
                            Skills = "C#, .NET"
                        });
                    }
                }
                // Add a few more sample jobs
                context.Jobs.AddRange(new[]
                {
                    new Job { Id = "J101", Title = ".NET Backend Engineer", Description = "APIs and services.", Salary = 90000, ImageURL = "manager.jpg", EmployerEmail = employerEmail, Status = "active", Location = "Penang", Type = "Hybrid", Skills = "C#, EF Core, SQL" },
                    new Job { Id = "J102", Title = "Frontend Developer", Description = "React/TypeScript UI.", Salary = 80000, ImageURL = "secretary.jpg", EmployerEmail = employerEmail, Status = "active", Location = "Selangor", Type = "Remote", Skills = "React, TS, CSS" }
                });
                context.SaveChanges();
            }
        }
        else
        {
            // Normalize existing jobs so they appear in Search
            var dirty = context.Jobs.Where(j => string.IsNullOrEmpty(j.Status) || j.EmployerEmail == null).ToList();
            foreach (var j in dirty)
            {
                if (string.IsNullOrEmpty(j.Status)) j.Status = "active";
                if (j.EmployerEmail == null) j.EmployerEmail = employerEmail;
                if (string.IsNullOrEmpty(j.Location)) j.Location = "Kuala Lumpur";
                if (string.IsNullOrEmpty(j.Type)) j.Type = "Full-time";
                if (string.IsNullOrEmpty(j.Skills)) j.Skills = "C#, .NET";
            }
            if (dirty.Count > 0) context.SaveChanges();
        }
    }
}