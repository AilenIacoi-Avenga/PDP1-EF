namespace EFCoreTestProject.Models;

/// <summary>
/// Book entity - Has many-to-one relationship with Author and many-to-many with Categories
/// </summary>
public class Book
{
    public int BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ISBN { get; set; } = string.Empty;
    public DateTime PublishedDate { get; set; }
    public decimal Price { get; set; }
    public int PageCount { get; set; }
    
    // Foreign key for Author (one-to-many)
    public int AuthorId { get; set; }
    
    // Navigation properties
    public virtual Author Author { get; set; } = null!;
    
    // Many-to-many relationship with Categories
    public virtual ICollection<Category> Categories { get; set; } = new List<Category>();
    
    // One-to-many relationship with Reviews
    public virtual ICollection<Review> Reviews { get; set; } = new List<Review>();
}
