using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace Demo.Models;

#nullable disable warnings

// View Models ----------------------------------------------------------------

public class LoginVM
{
    [StringLength(100)]
    // Allow local/test emails like employer@local
    [RegularExpression(@"^[^@\s]+@[^@\s]+$", ErrorMessage = "Invalid email.")]
    public string Email { get; set; }

    [StringLength(100, MinimumLength = 5)]
    [DataType(DataType.Password)]
    public string Password { get; set; }

    public bool RememberMe { get; set; }
}

public class RegisterVM
{
    [StringLength(100)]
    // Allow local/test emails like employer@local
    [RegularExpression(@"^[^@\s]+@[^@\s]+$", ErrorMessage = "Invalid email.")]
    [Remote("CheckEmail", "Account", ErrorMessage = "Duplicated {0}.")]
    public string Email { get; set; }

    [StringLength(100, MinimumLength = 5)]
    [DataType(DataType.Password)]
    public string Password { get; set; }

    [StringLength(100, MinimumLength = 5)]
    [Compare("Password")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    public string Confirm { get; set; }

    [StringLength(100)]
    public string Name { get; set; }

    [DataType(DataType.PhoneNumber)]
    // Relax to accept common local formats, optional field
    [RegularExpression(@"^$|^\+?[0-9\- ]{6,20}$", ErrorMessage = "Invalid phone number.")]
    public string PhoneNumber { get; set; }

    public IFormFile Photo { get; set; }
}

public class UpdatePasswordVM
{
    [StringLength(100, MinimumLength = 5)]
    [DataType(DataType.Password)]
    [Display(Name = "Current Password")]
    public string Current { get; set; }

    [StringLength(100, MinimumLength = 5)]
    [DataType(DataType.Password)]
    [Display(Name = "New Password")]
    public string New { get; set; }

    [StringLength(100, MinimumLength = 5)]
    [Compare("New")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    public string Confirm { get; set; }
}

public class UpdateProfileVM
{
    public string? Email { get; set; }

    [StringLength(100)]
    public string Name { get; set; }

    // Allow optional phone, common formats
    [DataType(DataType.PhoneNumber)]
    [RegularExpression(@"^$|^\+?[0-9\- ]{6,20}$", ErrorMessage = "Invalid phone number.")]
    public string? PhoneNumber { get; set; }

    public string? PhotoURL { get; set; }

    public IFormFile? Photo { get; set; }
}

public class ResetPasswordVM
{
    [StringLength(100)]
    [EmailAddress]
    public string Email { get; set; }
}

public class RegisterAdminVM
{
    [StringLength(100)]
    // Require Gmail address for admins
    [RegularExpression(@"(?i)^[^@\s]+@gmail\.com$", ErrorMessage = "Email must be a Gmail address.")]
    [Remote("CheckEmail", "Account", ErrorMessage = "Duplicated {0}.")]
    public string Email { get; set; }

    [StringLength(100, MinimumLength = 5)]
    [DataType(DataType.Password)]
    public string Password { get; set; }

    [StringLength(100, MinimumLength = 5)]
    [Compare("Password")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    public string Confirm { get; set; }

    [StringLength(100)]
    public string Name { get; set; }
}

// Job Application

public class ApplyVM
{
    [Display(Name = "Job")]
    public string JobId { get; set; }

    [Display(Name = "Interview Date")]
    [DataType(DataType.Date)]
    public DateOnly InterviewDate { get; set; }

    [Display(Name = "Cover Letter")]
    [DataType(DataType.MultilineText)]
    [StringLength(500)]
    public string Notes { get; set; }

    // Hidden field to store the selected job image name
    public string JobImageName { get; set; }
}

// Employer - Job CRUD
public class JobEditVM
{
    [StringLength(4, MinimumLength = 1)]
    public string? Id { get; set; }

    [StringLength(100)]
    public string Title { get; set; }

    [StringLength(500)]
    public string Description { get; set; }

    [Range(0, 9999)]
    public decimal Salary { get; set; }

    [StringLength(100)]
    public string? Location { get; set; }

    [StringLength(100)]
    public string? Type { get; set; }

    [StringLength(200)]
    public string? Skills { get; set; }

    [StringLength(20)]
    public string Status { get; set; } = "active";
    
    public IFormFile? Photo { get; set; }
    
    public string? ImageURL { get; set; }
}

// Company profile
public class CompanyVM
{
    [StringLength(150)]
    public string CompanyName { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(100)]
    public string? Location { get; set; }

    public IFormFile? Logo { get; set; }
    public string? LogoUrl { get; set; }

    // Multiple gallery photos
    public IFormFile[]? Gallery { get; set; }
}

// Resume
public class ResumeVM
{
    public string? FullName { get; set; }
    public string? Education { get; set; }
    public string? Experience { get; set; }
    public string? Skills { get; set; }
    public IFormFile? File { get; set; }
    public string? FileName { get; set; }
}

// Search
public class JobSearchVM
{
    public string? Keyword { get; set; }
    public string? Location { get; set; }
    public string? Type { get; set; }
    public string? Skills { get; set; }
    public decimal? MinSalary { get; set; }
    public decimal? MaxSalary { get; set; }
}

// Applicants
public class ApplicantUpdateVM
{
    public int ApplicationId { get; set; }
    [StringLength(20)]
    public string Status { get; set; }
}
