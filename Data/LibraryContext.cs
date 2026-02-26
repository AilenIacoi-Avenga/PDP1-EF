using Microsoft.EntityFrameworkCore;
using EFCoreTestProject.Models;

namespace EFCoreTestProject.Data;

/// <summary>
/// DbContext with Fluent API configuration demonstrating different mapping strategies
/// </summary>
public class LibraryContext : DbContext
{
    public DbSet<Author> Authors { get; set; }
    public DbSet<Book> Books { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<Review> Reviews { get; set; }
    
    public LibraryContext(DbContextOptions<LibraryContext> options) : base(options)
    {
    }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        // ===== Author Configuration =====
        modelBuilder.Entity<Author>(entity =>
        {
            entity.HasKey(a => a.AuthorId);
            
            entity.Property(a => a.FirstName)
                .IsRequired()
                .HasMaxLength(100);
                
            entity.Property(a => a.LastName)
                .IsRequired()
                .HasMaxLength(100);
                
            entity.Property(a => a.Country)
                .HasMaxLength(100);
                
            // Index for better query performance
            entity.HasIndex(a => new { a.LastName, a.FirstName })
                .HasDatabaseName("IX_Author_Name");
                
            // Ignore computed properties
            entity.Ignore(a => a.FullName);
            entity.Ignore(a => a.Age);
        });
        
        // ===== Book Configuration =====
        modelBuilder.Entity<Book>(entity =>
        {
            entity.HasKey(b => b.BookId);
            
            entity.Property(b => b.Title)
                .IsRequired()
                .HasMaxLength(200);
                
            entity.Property(b => b.ISBN)
                .IsRequired()
                .HasMaxLength(20);
                
            entity.Property(b => b.Price)
                .HasPrecision(18, 2);
                
            // Unique constraint on ISBN
            entity.HasIndex(b => b.ISBN)
                .IsUnique()
                .HasDatabaseName("IX_Book_ISBN");
                
            // One-to-many relationship: Book -> Author
            entity.HasOne(b => b.Author)
                .WithMany(a => a.Books)
                .HasForeignKey(b => b.AuthorId)
                .OnDelete(DeleteBehavior.Restrict); // Prevent cascade delete
        });
        
        // ===== Category Configuration =====
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(c => c.CategoryId);
            
            entity.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(100);
                
            entity.Property(c => c.Description)
                .HasMaxLength(500);
                
            entity.HasIndex(c => c.Name)
                .IsUnique();
        });
        
        // ===== Review Configuration =====
        modelBuilder.Entity<Review>(entity =>
        {
            entity.HasKey(r => r.ReviewId);
            
            entity.Property(r => r.ReviewerName)
                .IsRequired()
                .HasMaxLength(150);
                
            entity.Property(r => r.Comment)
                .HasMaxLength(1000);
                
            entity.Property(r => r.Rating)
                .IsRequired();
                
            // Check constraint for Rating (1-5) - New EF Core 9 syntax
            entity.ToTable(t => t.HasCheckConstraint("CK_Review_Rating", "[Rating] >= 1 AND [Rating] <= 5"));
            
            // One-to-many relationship: Review -> Book
            entity.HasOne(r => r.Book)
                .WithMany(b => b.Reviews)
                .HasForeignKey(r => r.BookId)
                .OnDelete(DeleteBehavior.Cascade); // Cascade delete reviews when book is deleted
        });
        
        // ===== Many-to-Many Configuration: Book <-> Category =====
        // EF Core 5+ supports many-to-many without explicit join entity
        modelBuilder.Entity<Book>()
            .HasMany(b => b.Categories)
            .WithMany(c => c.Books)
            .UsingEntity<Dictionary<string, object>>(
                "BookCategory", // Join table name
                j => j.HasOne<Category>().WithMany().HasForeignKey("CategoryId"),
                j => j.HasOne<Book>().WithMany().HasForeignKey("BookId"),
                j =>
                {
                    j.HasKey("BookId", "CategoryId");
                    j.ToTable("BookCategories");
                }
            );
        
        // Seed data for testing
        SeedData(modelBuilder);
    }
    
    private void SeedData(ModelBuilder modelBuilder)
    {
        // Authors
        modelBuilder.Entity<Author>().HasData(
            new Author { AuthorId = 1, FirstName = "Gabriel", LastName = "García Márquez", BirthDate = new DateTime(1927, 3, 6), Country = "Colombia" },
            new Author { AuthorId = 2, FirstName = "Jorge Luis", LastName = "Borges", BirthDate = new DateTime(1899, 8, 24), Country = "Argentina" },
            new Author { AuthorId = 3, FirstName = "Isabel", LastName = "Allende", BirthDate = new DateTime(1942, 8, 2), Country = "Chile" }
        );
        
        // Categories
        modelBuilder.Entity<Category>().HasData(
            new Category { CategoryId = 1, Name = "Fiction", Description = "Literary fiction" },
            new Category { CategoryId = 2, Name = "Magic Realism", Description = "Magical realism genre" },
            new Category { CategoryId = 3, Name = "Short Stories", Description = "Collections of short stories" },
            new Category { CategoryId = 4, Name = "Historical Fiction", Description = "Fiction set in historical periods" }
        );
        
        // Books
        modelBuilder.Entity<Book>().HasData(
            new Book { BookId = 1, Title = "Cien años de soledad", ISBN = "978-0307474728", AuthorId = 1, PublishedDate = new DateTime(1967, 5, 30), Price = 19.99m, PageCount = 417 },
            new Book { BookId = 2, Title = "El amor en los tiempos del cólera", ISBN = "978-0307387387", AuthorId = 1, PublishedDate = new DateTime(1985, 9, 5), Price = 17.99m, PageCount = 368 },
            new Book { BookId = 3, Title = "Ficciones", ISBN = "978-0802130303", AuthorId = 2, PublishedDate = new DateTime(1944, 1, 1), Price = 15.99m, PageCount = 174 },
            new Book { BookId = 4, Title = "El Aleph", ISBN = "978-0142437889", AuthorId = 2, PublishedDate = new DateTime(1949, 6, 1), Price = 14.99m, PageCount = 210 },
            new Book { BookId = 5, Title = "La casa de los espíritus", ISBN = "978-1501117015", AuthorId = 3, PublishedDate = new DateTime(1982, 1, 1), Price = 18.99m, PageCount = 448 }
        );
        
        // Many-to-many relationships (BookCategories)
        modelBuilder.Entity("BookCategory").HasData(
            new { BookId = 1, CategoryId = 1 },
            new { BookId = 1, CategoryId = 2 },
            new { BookId = 2, CategoryId = 1 },
            new { BookId = 2, CategoryId = 2 },
            new { BookId = 3, CategoryId = 1 },
            new { BookId = 3, CategoryId = 3 },
            new { BookId = 4, CategoryId = 1 },
            new { BookId = 4, CategoryId = 3 },
            new { BookId = 5, CategoryId = 1 },
            new { BookId = 5, CategoryId = 4 }
        );
        
        // Reviews
        modelBuilder.Entity<Review>().HasData(
            new Review { ReviewId = 1, BookId = 1, ReviewerName = "John Doe", Rating = 5, Comment = "A masterpiece!", ReviewDate = new DateTime(2024, 1, 15) },
            new Review { ReviewId = 2, BookId = 1, ReviewerName = "Jane Smith", Rating = 5, Comment = "Incredible storytelling", ReviewDate = new DateTime(2024, 2, 20) },
            new Review { ReviewId = 3, BookId = 2, ReviewerName = "Carlos López", Rating = 4, Comment = "Beautiful love story", ReviewDate = new DateTime(2024, 3, 10) },
            new Review { ReviewId = 4, BookId = 3, ReviewerName = "Maria García", Rating = 5, Comment = "Mind-bending stories", ReviewDate = new DateTime(2024, 1, 5) },
            new Review { ReviewId = 5, BookId = 5, ReviewerName = "Ana Rodríguez", Rating = 4, Comment = "Compelling family saga", ReviewDate = new DateTime(2024, 2, 28) }
        );
    }
}
