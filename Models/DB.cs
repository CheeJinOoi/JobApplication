using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Demo.Models;

#nullable disable warnings

public class DB : DbContext
{
    public DB(DbContextOptions options) : base(options) { }

    // DB Sets
    public DbSet<User> Users { get; set; }
    public DbSet<Admin> Admins { get; set; }
    public DbSet<Member> Members { get; set; }
    public DbSet<Employer> Employers { get; set; }

    public DbSet<Job> Jobs { get; set; }
    public DbSet<Interview> Interviews { get; set; }
    public DbSet<Application> Applications { get; set; }
    public DbSet<Resume> Resumes { get; set; }
    public DbSet<CompanyProfile> CompanyProfiles { get; set; }

    public DbSet<ChatMessage> ChatMessages { get; set; }
    public DbSet<ChatHide> ChatHides { get; set; }

    // Explicit model configuration to avoid shadow FKs
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Resume has PK = JobSeekerEmail and FK to Member.Email (TPH in Users table)
        modelBuilder.Entity<Resume>()
            .HasKey(r => r.JobSeekerEmail);

        modelBuilder.Entity<Resume>()
            .HasOne(r => r.JobSeeker)
            .WithOne() // Member does not have a Resume navigation
            .HasForeignKey<Resume>(r => r.JobSeekerEmail)
            .HasPrincipalKey<Member>(m => m.Email)
            .OnDelete(DeleteBehavior.Cascade);

        // Hidden chat mapping (optional FK, not required to exist at runtime)
        modelBuilder.Entity<ChatHide>()
            .HasIndex(h => new { h.MessageId, h.UserEmail })
            .IsUnique();
    }
}

// Entity Classes -------------------------------------------------------------

public class ChatHide
{
    [Key]
    public int Id { get; set; }
    public int MessageId { get; set; }
    [MaxLength(100)] public string UserEmail { get; set; }
}

public class User
{
    [Key, MaxLength(100)]
    public string Email { get; set; }
    [MaxLength(100)]
    public string Hash { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }

    // Admin control: ban flag
    public bool IsBanned { get; set; } = false;

    public string Role => GetType().Name;
}

public class Admin : User
{

}

public class Employer : User
{
    [MaxLength(20)]
    public string? PhoneNumber { get; set; }
    
    [MaxLength(100)]
    public string PhotoURL { get; set; }
    
    // Navigation
    public CompanyProfile? Company { get; set; }
    public List<Job> Jobs { get; set; } = [];
}

public class Member : User
{
    [MaxLength(100)]
    public string PhotoURL { get; set; }

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    // Navigation Properties
    public List<Interview> Interviews { get; set; } = [];
}

// Job, Interview

public class Job
{
    [Key, MaxLength(4)]
    public string Id { get; set; }

    [MaxLength(100)]
    public string Title { get; set; }

    [MaxLength(500)]
    public string Description { get; set; }

    [Precision(6, 2)]
    public decimal Salary { get; set; }

    [MaxLength(100)]
    public string ImageURL { get; set; }

    [MaxLength(100)]
    public string? Location { get; set; }

    [MaxLength(100)]
    public string? Type { get; set; } // full-time, remote, contract, etc.

    [MaxLength(200)]
    public string? Skills { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = "active"; // active, expired, draft

    // Foreign Key to Employer
    public string? EmployerEmail { get; set; }

    // Navigation Properties
    public Employer? Employer { get; set; }
    public List<Interview> Interviews { get; set; } = [];
    public List<Application> Applications { get; set; } = [];
}

public class Interview
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public DateOnly InterviewDate { get; set; }

    [MaxLength(100)]
    public string Status { get; set; } = "Pending";

    [MaxLength(500)]
    public string Notes { get; set; }

    // Foreign Keys (MemberEmail, JobId)
    public string MemberEmail { get; set; }
    public string JobId { get; set; }

    // Navigation Properties
    public Member Member { get; set; }
    public Job Job { get; set; }
}

// Applications (JobSeeker applies for a Job)
public class Application
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [MaxLength(100)]
    public string JobSeekerEmail { get; set; } // Member email

    [MaxLength(4)]
    public string JobId { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = "Applied"; // Applied, Shortlisted, Rejected, Withdrawn

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Member JobSeeker { get; set; }
    public Job Job { get; set; }
}

// Company profile for employers
public class CompanyProfile
{
    [Key]
    [MaxLength(100)]
    public string EmployerEmail { get; set; }

    [MaxLength(150)]
    public string CompanyName { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(100)]
    public string? LogoUrl { get; set; }

    [MaxLength(100)]
    public string? Location { get; set; }

    // Navigation
    public Employer Employer { get; set; }
}

// Resume for JobSeeker
public class Resume
{
    [Key]
    [MaxLength(100)]
    public string JobSeekerEmail { get; set; }

    [MaxLength(100)]
    public string? FileName { get; set; } // uploaded pdf/doc

    [MaxLength(100)]
    public string? FullName { get; set; }

    [MaxLength(200)]
    public string? Education { get; set; }

    [MaxLength(300)]
    public string? Experience { get; set; }

    [MaxLength(200)]
    public string? Skills { get; set; }

    // Navigation
    public Member JobSeeker { get; set; }
}

// Chat message persistence
public class ChatMessage
{
    [Key]
    public int Id { get; set; }

    [MaxLength(100)]
    public string From { get; set; }

    [MaxLength(100)]
    public string To { get; set; }

    [MaxLength(1000)]
    public string Text { get; set; }

    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}
