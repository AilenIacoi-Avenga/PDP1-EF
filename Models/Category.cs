namespace EFCoreTestProject.Models;

/// <summary>
/// Category entity - Has many-to-many relationship with Books
/// </summary>
public class Category
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    
    // Many-to-many relationship with Books
    public virtual ICollection<Book> Books { get; set; } = new List<Book>();
}
