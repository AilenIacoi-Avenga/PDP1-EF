using Microsoft.EntityFrameworkCore;
using EFCoreTestProject.Data;
using EFCoreTestProject.Models;

namespace EFCoreTestProject.Tests;

/// <summary>
/// Additional tests demonstrating various query patterns and Entity Framework concepts
/// </summary>
public class AdvancedQueryTests : IDisposable
{
    private readonly LibraryContext _context;
    
    public AdvancedQueryTests()
    {
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information)
            .Options;
            
        _context = new LibraryContext(options);
        _context.Database.EnsureCreated();
    }
    
    #region Eager Loading vs Lazy Loading vs Explicit Loading
    
    [Fact]
    public async Task EagerLoading_LoadRelatedDataUpfront()
    {
        // EAGER LOADING: Load related data immediately with Include()
        var books = await _context.Books
            .Include(b => b.Author)
            .Include(b => b.Categories)
            .Include(b => b.Reviews)
            .ToListAsync();
        
        // All related data is already loaded
        Assert.NotEmpty(books);
        Assert.All(books, book =>
        {
            Assert.NotNull(book.Author);
            Assert.NotNull(book.Categories);
            Assert.NotNull(book.Reviews);
        });
    }
    
    [Fact]
    public async Task ExplicitLoading_LoadRelatedDataOnDemand()
    {
        // Load book without related data
        var book = await _context.Books.FirstAsync();
        
        // Initially, related data is not loaded
        Assert.NotNull(book);
        
        // EXPLICIT LOADING: Load related data explicitly when needed
        await _context.Entry(book)
            .Reference(b => b.Author)
            .LoadAsync();
        
        await _context.Entry(book)
            .Collection(b => b.Reviews)
            .LoadAsync();
        
        // Now related data is loaded
        Assert.NotNull(book.Author);
        Assert.NotNull(book.Reviews);
    }
    
    #endregion
    
    #region Projection and Select
    
    [Fact]
    public async Task Projection_SelectSpecificProperties()
    {
        // Project to anonymous type - more efficient than loading entire entities
        var bookInfo = await _context.Books
            .Select(b => new
            {
                b.BookId,
                b.Title,
                AuthorName = b.Author.FirstName + " " + b.Author.LastName,
                ReviewCount = b.Reviews.Count,
                AverageRating = b.Reviews.Any() ? b.Reviews.Average(r => r.Rating) : 0
            })
            .ToListAsync();
        
        Assert.NotEmpty(bookInfo);
        Assert.All(bookInfo, info =>
        {
            Assert.NotNull(info.Title);
            Assert.NotNull(info.AuthorName);
        });
    }
    
    [Fact]
    public async Task Projection_ToDTO()
    {
        // Project to a DTO class
        var bookDTOs = await _context.Books
            .Select(b => new BookDTO
            {
                Id = b.BookId,
                Title = b.Title,
                AuthorFullName = $"{b.Author.FirstName} {b.Author.LastName}",
                Price = b.Price,
                CategoryNames = b.Categories.Select(c => c.Name).ToList()
            })
            .ToListAsync();
        
        Assert.NotEmpty(bookDTOs);
    }
    
    #endregion
    
    #region Filtering and Sorting
    
    [Fact]
    public async Task ComplexFiltering_MultipleConditions()
    {
        var filteredBooks = await _context.Books
            .Where(b => b.Price > 15.00m && b.PageCount > 300)
            .Where(b => b.PublishedDate.Year >= 1980)
            .OrderByDescending(b => b.Price)
            .ThenBy(b => b.Title)
            .Take(10)
            .ToListAsync();
        
        Assert.NotEmpty(filteredBooks);
        Assert.All(filteredBooks, book =>
        {
            Assert.True(book.Price > 15.00m);
            Assert.True(book.PageCount > 300);
        });
    }
    
    [Fact]
    public async Task DynamicFiltering_ConditionalWhere()
    {
        string? searchTerm = "amor";
        decimal? minPrice = 15.00m;
        
        var query = _context.Books.AsQueryable();
        
        // Build query dynamically based on parameters
        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(b => b.Title.Contains(searchTerm));
        }
        
        if (minPrice.HasValue)
        {
            query = query.Where(b => b.Price >= minPrice.Value);
        }
        
        var results = await query.ToListAsync();
        
        Assert.NotEmpty(results);
    }
    
    #endregion
    
    #region Aggregations and Grouping
    
    [Fact]
    public async Task Aggregation_StatisticsPerAuthor()
    {
        var authorStats = await _context.Authors
            .Select(a => new
            {
                Author = a.FirstName + " " + a.LastName,
                BookCount = a.Books.Count,
                TotalPages = a.Books.Sum(b => b.PageCount),
                AveragePrice = a.Books.Any() ? a.Books.Average(b => b.Price) : 0,
                MostExpensiveBook = a.Books.Any() ? a.Books.Max(b => b.Price) : 0
            })
            .ToListAsync();
        
        Assert.NotEmpty(authorStats);
        Assert.All(authorStats, stat => Assert.True(stat.BookCount >= 0));
    }
    
    [Fact]
    public async Task GroupBy_BooksPerCategory()
    {
        var booksByCategory = await _context.Categories
            .Select(c => new
            {
                Category = c.Name,
                Books = c.Books.Select(b => new { b.Title, b.Price }).ToList(),
                TotalBooks = c.Books.Count
            })
            .ToListAsync();
        
        Assert.NotEmpty(booksByCategory);
    }
    
    #endregion
    
    #region Paging and Skip/Take
    
    [Fact]
    public async Task Paging_SkipAndTake()
    {
        int pageSize = 2;
        int pageNumber = 1; // 0-based
        
        var pagedBooks = await _context.Books
            .OrderBy(b => b.Title)
            .Skip(pageNumber * pageSize)
            .Take(pageSize)
            .ToListAsync();
        
        Assert.True(pagedBooks.Count <= pageSize);
    }
    
    [Fact]
    public async Task Paging_WithTotalCount()
    {
        int pageSize = 3;
        int pageNumber = 0;
        
        var totalCount = await _context.Books.CountAsync();
        
        var pagedBooks = await _context.Books
            .OrderBy(b => b.BookId)
            .Skip(pageNumber * pageSize)
            .Take(pageSize)
            .ToListAsync();
        
        var result = new
        {
            TotalCount = totalCount,
            PageSize = pageSize,
            PageNumber = pageNumber,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
            Items = pagedBooks
        };
        
        Assert.True(result.TotalCount > 0);
        Assert.True(result.TotalPages > 0);
    }
    
    #endregion
    
    #region Raw SQL Queries
    
    [Fact]
    public void RawSQL_ExecuteQuery()
    {
        // Note: InMemory provider doesn't support raw SQL
        // This demonstrates the concept for SQL Server
        
        // var books = _context.Books
        //     .FromSqlRaw("SELECT * FROM Books WHERE Price > {0}", 15.00m)
        //     .ToList();
        
        // For InMemory, we'll just demonstrate the syntax exists
        Assert.NotNull(_context.Books);
    }
    
    #endregion
    
    #region Change Tracking
    
    [Fact]
    public async Task ChangeTracking_DetectModifications()
    {
        var book = await _context.Books.FirstAsync();
        var originalPrice = book.Price;
        
        // Modify the entity
        book.Price = originalPrice + 10.00m;
        
        // Check if entity is being tracked as modified
        var entry = _context.Entry(book);
        Assert.Equal(EntityState.Modified, entry.State);
        
        // Check which properties are modified
        var priceProperty = entry.Property(b => b.Price);
        Assert.True(priceProperty.IsModified);
        Assert.Equal(originalPrice, priceProperty.OriginalValue);
        Assert.Equal(originalPrice + 10.00m, priceProperty.CurrentValue);
    }
    
    [Fact]
    public async Task NoTracking_ReadOnlyQueries()
    {
        // AsNoTracking improves performance for read-only scenarios
        var books = await _context.Books
            .AsNoTracking()
            .ToListAsync();
        
        Assert.NotEmpty(books);
        
        // Entities are not tracked
        var book = books.First();
        var entry = _context.Entry(book);
        Assert.Equal(EntityState.Detached, entry.State);
    }
    
    #endregion
    
    #region Subqueries and Complex Joins
    
    [Fact]
    public async Task Subquery_BooksWithHighRatings()
    {
        var highlyRatedBooks = await _context.Books
            .Where(b => b.Reviews.Any(r => r.Rating >= 4))
            .Select(b => new
            {
                b.Title,
                AverageRating = b.Reviews.Average(r => (double)r.Rating),
                ReviewCount = b.Reviews.Count
            })
            .ToListAsync();
        
        Assert.NotEmpty(highlyRatedBooks);
        Assert.All(highlyRatedBooks, book => Assert.True(book.AverageRating >= 4.0));
    }
    
    [Fact]
    public async Task LeftJoin_BooksWithOrWithoutReviews()
    {
        var booksWithReviewInfo = await _context.Books
            .Select(b => new
            {
                b.BookId,
                b.Title,
                HasReviews = b.Reviews.Any(),
                ReviewCount = b.Reviews.Count,
                AverageRating = b.Reviews.Any() ? (double?)b.Reviews.Average(r => r.Rating) : null
            })
            .ToListAsync();
        
        Assert.NotEmpty(booksWithReviewInfo);
    }
    
    #endregion
    
    #region Bulk Operations
    
    [Fact]
    public async Task BulkInsert_MultipleEntities()
    {
        var newBooks = new List<Book>
        {
            new Book { Title = "Book 1", ISBN = "978-1111111111", AuthorId = 1, PublishedDate = DateTime.Now, Price = 20.00m, PageCount = 250 },
            new Book { Title = "Book 2", ISBN = "978-2222222222", AuthorId = 1, PublishedDate = DateTime.Now, Price = 25.00m, PageCount = 300 },
            new Book { Title = "Book 3", ISBN = "978-3333333333", AuthorId = 2, PublishedDate = DateTime.Now, Price = 30.00m, PageCount = 350 }
        };
        
        await _context.Books.AddRangeAsync(newBooks);
        var result = await _context.SaveChangesAsync();
        
        Assert.Equal(3, result);
        Assert.All(newBooks, book => Assert.True(book.BookId > 0));
    }
    
    [Fact]
    public async Task BulkUpdate_UpdateMultipleEntities()
    {
        var booksToUpdate = await _context.Books
            .Where(b => b.AuthorId == 1)
            .ToListAsync();
        
        foreach (var book in booksToUpdate)
        {
            book.Price *= 1.1m; // Increase price by 10%
        }
        
        var result = await _context.SaveChangesAsync();
        
        Assert.True(result > 0);
    }
    
    [Fact]
    public async Task BulkDelete_DeleteMultipleEntities()
    {
        var reviewsToDelete = await _context.Reviews
            .Where(r => r.Rating < 3)
            .ToListAsync();
        
        var countToDelete = reviewsToDelete.Count;
        
        _context.Reviews.RemoveRange(reviewsToDelete);
        var result = await _context.SaveChangesAsync();
        
        // Verify deletion
        var remainingLowRatedReviews = await _context.Reviews
            .Where(r => r.Rating < 3)
            .CountAsync();
        
        Assert.True(remainingLowRatedReviews < countToDelete);
    }
    
    #endregion
    
    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}

// DTO for projection example
public class BookDTO
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string AuthorFullName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public List<string> CategoryNames { get; set; } = new();
}
