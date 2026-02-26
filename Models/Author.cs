namespace EFCoreTestProject.Models;

/// <summary>
/// Author entity - Has one-to-many relationship with Books
/// </summary>
public class Author
{
    public int AuthorId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateTime BirthDate { get; set; }
    public string Country { get; set; } = string.Empty;
    
    // Navigation property: One author can have many books
    public virtual ICollection<Book> Books { get; set; } = new List<Book>();
    
    // Computed property for demonstration
    public string FullName => $"{FirstName} {LastName}";
    public int Age => DateTime.Now.Year - BirthDate.Year;
}
