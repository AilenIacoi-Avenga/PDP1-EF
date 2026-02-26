namespace EFCoreTestProject.Models;

/// <summary>
/// Review entity - Has many-to-one relationship with Book
/// </summary>
public class Review
{
    public int ReviewId { get; set; }
    public string ReviewerName { get; set; } = string.Empty;
    public int Rating { get; set; } // 1-5
    public string Comment { get; set; } = string.Empty;
    public DateTime ReviewDate { get; set; }
    
    // Foreign key for Book
    public int BookId { get; set; }
    
    // Navigation property
    public virtual Book Book { get; set; } = null!;
}
