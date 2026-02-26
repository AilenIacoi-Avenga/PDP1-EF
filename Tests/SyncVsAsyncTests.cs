using Microsoft.EntityFrameworkCore;
using EFCoreTestProject.Data;
using EFCoreTestProject.Models;
using System.Diagnostics;

namespace EFCoreTestProject.Tests;

/// <summary>
/// Tests demonstrating Synchronous vs Asynchronous methods in EF Core
/// </summary>
public class SyncVsAsyncTests : IDisposable
{
    private readonly LibraryContext _context;
    
    public SyncVsAsyncTests()
    {
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .Options;
            
        _context = new LibraryContext(options);
        _context.Database.EnsureCreated();
    }
    
    #region Synchronous Methods
    
    [Fact]
    public void Sync_GetAllBooks_ReturnsBooks()
    {
        // Synchronous query - blocks the thread until complete
        var books = _context.Books.ToList();
        
        Assert.NotEmpty(books);
        Assert.True(books.Count >= 5);
    }
    
    [Fact]
    public void Sync_GetBookById_ReturnsCorrectBook()
    {
        // Synchronous Find - blocks until found
        var book = _context.Books.Find(1);
        
        Assert.NotNull(book);
        Assert.Equal(1, book.BookId);
    }
    
    [Fact]
    public void Sync_AddBook_SavesSuccessfully()
    {
        // Synchronous Add and SaveChanges
        var newBook = new Book
        {
            Title = "Test Book Sync",
            ISBN = "978-0000000001",
            AuthorId = 1,
            PublishedDate = DateTime.Now,
            Price = 25.99m,
            PageCount = 300
        };
        
        _context.Books.Add(newBook);
        int result = _context.SaveChanges(); // Synchronous save
        
        Assert.True(result > 0);
        Assert.True(newBook.BookId > 0);
    }
    
    [Fact]
    public void Sync_UpdateBook_UpdatesSuccessfully()
    {
        var book = _context.Books.First();
        book.Price = 99.99m;
        
        int result = _context.SaveChanges();
        
        Assert.True(result > 0);
        
        // Verify update
        var updatedBook = _context.Books.Find(book.BookId);
        Assert.Equal(99.99m, updatedBook!.Price);
    }
    
    [Fact]
    public void Sync_DeleteBook_DeletesSuccessfully()
    {
        var book = _context.Books.First();
        var bookId = book.BookId;
        
        _context.Books.Remove(book);
        int result = _context.SaveChanges();
        
        Assert.True(result > 0);
        
        // Verify deletion
        var deletedBook = _context.Books.Find(bookId);
        Assert.Null(deletedBook);
    }
    
    [Fact]
    public void Sync_ComplexQuery_WithIncludes()
    {
        var books = _context.Books
            .Include(b => b.Author)
            .Include(b => b.Categories)
            .Where(b => b.Price > 15.00m)
            .OrderByDescending(b => b.Price)
            .ToList();
        
        Assert.NotEmpty(books);
        Assert.All(books, book =>
        {
            Assert.NotNull(book.Author);
            Assert.True(book.Price > 15.00m);
        });
    }
    
    #endregion
    
    #region Asynchronous Methods
    
    [Fact]
    public async Task Async_GetAllBooks_ReturnsBooks()
    {
        // Asynchronous query - frees up the thread while waiting
        var books = await _context.Books.ToListAsync();
        
        Assert.NotEmpty(books);
        Assert.True(books.Count >= 5);
    }
    
    [Fact]
    public async Task Async_GetBookById_ReturnsCorrectBook()
    {
        // Asynchronous Find
        var book = await _context.Books.FindAsync(1);
        
        Assert.NotNull(book);
        Assert.Equal(1, book.BookId);
    }
    
    [Fact]
    public async Task Async_AddBook_SavesSuccessfully()
    {
        var newBook = new Book
        {
            Title = "Test Book Async",
            ISBN = "978-0000000002",
            AuthorId = 1,
            PublishedDate = DateTime.Now,
            Price = 29.99m,
            PageCount = 350
        };
        
        await _context.Books.AddAsync(newBook); // Async add
        int result = await _context.SaveChangesAsync(); // Async save
        
        Assert.True(result > 0);
        Assert.True(newBook.BookId > 0);
    }
    
    [Fact]
    public async Task Async_UpdateBook_UpdatesSuccessfully()
    {
        var book = await _context.Books.FirstAsync();
        book.Price = 88.88m;
        
        int result = await _context.SaveChangesAsync();
        
        Assert.True(result > 0);
        
        // Verify update
        var updatedBook = await _context.Books.FindAsync(book.BookId);
        Assert.Equal(88.88m, updatedBook!.Price);
    }
    
    [Fact]
    public async Task Async_DeleteBook_DeletesSuccessfully()
    {
        var book = await _context.Books.FirstAsync();
        var bookId = book.BookId;
        
        _context.Books.Remove(book);
        int result = await _context.SaveChangesAsync();
        
        Assert.True(result > 0);
        
        // Verify deletion
        var deletedBook = await _context.Books.FindAsync(bookId);
        Assert.Null(deletedBook);
    }
    
    [Fact]
    public async Task Async_ComplexQuery_WithIncludes()
    {
        var books = await _context.Books
            .Include(b => b.Author)
            .Include(b => b.Categories)
            .Where(b => b.Price > 15.00m)
            .OrderByDescending(b => b.Price)
            .ToListAsync();
        
        Assert.NotEmpty(books);
        Assert.All(books, book =>
        {
            Assert.NotNull(book.Author);
            Assert.True(book.Price > 15.00m);
        });
    }
    
    [Fact]
    public async Task Async_CountRecords_ReturnsCorrectCount()
    {
        var bookCount = await _context.Books.CountAsync();
        var authorCount = await _context.Authors.CountAsync();
        
        Assert.True(bookCount >= 5);
        Assert.True(authorCount >= 3);
    }
    
    [Fact]
    public async Task Async_AnyCheck_ReturnsBoolean()
    {
        var hasExpensiveBooks = await _context.Books.AnyAsync(b => b.Price > 50.00m);
        var hasColombianAuthors = await _context.Authors.AnyAsync(a => a.Country == "Colombia");
        
        // Based on seed data
        Assert.False(hasExpensiveBooks); // No books over $50
        Assert.True(hasColombianAuthors); // Gabriel García Márquez is Colombian
    }
    
    [Fact]
    public async Task Async_FirstOrDefault_HandlesNoResults()
    {
        var nonExistentBook = await _context.Books
            .FirstOrDefaultAsync(b => b.ISBN == "999-9999999999");
        
        Assert.Null(nonExistentBook);
    }
    
    [Fact]
    public async Task Async_SingleOrDefault_WithUniqueConstraint()
    {
        var book = await _context.Books
            .SingleOrDefaultAsync(b => b.ISBN == "978-0307474728");
        
        Assert.NotNull(book);
        Assert.Equal("Cien años de soledad", book.Title);
    }
    
    #endregion
    
    #region Performance Comparison
    
    [Fact]
    public void PerformanceComparison_SyncVsAsync_MultipleQueries()
    {
        var stopwatch = Stopwatch.StartNew();
        
        // Synchronous execution
        var books1 = _context.Books.ToList();
        var authors1 = _context.Authors.ToList();
        var categories1 = _context.Categories.ToList();
        
        stopwatch.Stop();
        var syncTime = stopwatch.ElapsedMilliseconds;
        
        // For in-memory database, times will be similar
        // In real scenarios with network latency, async would be more efficient
        Assert.NotEmpty(books1);
        Assert.NotEmpty(authors1);
        Assert.NotEmpty(categories1);
    }
    
    [Fact]
    public async Task PerformanceComparison_AsyncAwait_MultipleQueries()
    {
        var stopwatch = Stopwatch.StartNew();
        
        // Asynchronous execution (sequential awaits)
        var books = await _context.Books.ToListAsync();
        var authors = await _context.Authors.ToListAsync();
        var categories = await _context.Categories.ToListAsync();
        
        stopwatch.Stop();
        var asyncTime = stopwatch.ElapsedMilliseconds;
        
        Assert.NotEmpty(books);
        Assert.NotEmpty(authors);
        Assert.NotEmpty(categories);
    }
    
    [Fact]
    public async Task Async_StreamResults_ForLargeDatasets()
    {
        // AsAsyncEnumerable allows streaming results
        var count = 0;
        
        await foreach (var book in _context.Books.AsAsyncEnumerable())
        {
            Assert.NotNull(book);
            count++;
        }
        
        Assert.True(count >= 5);
    }
    
    #endregion
    
    #region Transaction Support
    
    [Fact]
    public void Sync_Transaction_CommitsSuccessfully()
    {
        using var transaction = _context.Database.BeginTransaction();
        
        try
        {
            var newAuthor = new Author
            {
                FirstName = "Test",
                LastName = "Author",
                BirthDate = DateTime.Now.AddYears(-30),
                Country = "USA"
            };
            
            _context.Authors.Add(newAuthor);
            _context.SaveChanges();
            
            transaction.Commit();
            
            var savedAuthor = _context.Authors
                .FirstOrDefault(a => a.FirstName == "Test" && a.LastName == "Author");
            Assert.NotNull(savedAuthor);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
    
    [Fact]
    public async Task Async_Transaction_CommitsSuccessfully()
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        
        try
        {
            var newAuthor = new Author
            {
                FirstName = "Async",
                LastName = "Author",
                BirthDate = DateTime.Now.AddYears(-40),
                Country = "UK"
            };
            
            await _context.Authors.AddAsync(newAuthor);
            await _context.SaveChangesAsync();
            
            await transaction.CommitAsync();
            
            var savedAuthor = await _context.Authors
                .FirstOrDefaultAsync(a => a.FirstName == "Async" && a.LastName == "Author");
            Assert.NotNull(savedAuthor);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
    
    [Fact]
    public async Task Async_Transaction_RollbackOnError()
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        
        try
        {
            var newBook = new Book
            {
                Title = "Rollback Test",
                ISBN = "978-0000000003",
                AuthorId = 1,
                PublishedDate = DateTime.Now,
                Price = 19.99m,
                PageCount = 200
            };
            
            await _context.Books.AddAsync(newBook);
            await _context.SaveChangesAsync();
            
            // Simulate error
            throw new InvalidOperationException("Simulated error");
            
            #pragma warning disable CS0162 // Unreachable code detected
            await transaction.CommitAsync(); // This won't execute
            #pragma warning restore CS0162
        }
        catch (InvalidOperationException)
        {
            await transaction.RollbackAsync();
            
            // Verify book was not saved
            var book = await _context.Books
                .FirstOrDefaultAsync(b => b.Title == "Rollback Test");
            Assert.Null(book);
        }
    }
    
    #endregion
    
    #region Demostracion: Diferencia Real Sync vs Async
    
    /// <summary>
    /// DEMO: Este test demuestra que await NO bloquea el thread
    /// </summary>
    [Fact]
    public async Task Demo_AwaitNoBloquea_ThreadEsLiberado()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("DEMOSTRACION: await NO bloquea el thread");
        Console.WriteLine("========================================\n");
        
        // Simular 3 queries que tardan tiempo
        var stopwatch = Stopwatch.StartNew();
        
        Console.WriteLine("🔵 SYNC (BLOQUEA): Ejecutando 3 queries secuencialmente...");
        var syncStart = Stopwatch.StartNew();
        
        var books1 = _context.Books.ToList();  // BLOQUEA thread ~100ms
        Console.WriteLine($"  Query 1 sync completada - Thread estuvo BLOQUEADO");
        
        var books2 = _context.Books.ToList();  // BLOQUEA thread ~100ms
        Console.WriteLine($"  Query 2 sync completada - Thread estuvo BLOQUEADO");
        
        var books3 = _context.Books.ToList();  // BLOQUEA thread ~100ms
        Console.WriteLine($"  Query 3 sync completada - Thread estuvo BLOQUEADO");
        
        syncStart.Stop();
        Console.WriteLine($"⏱️  Total SYNC: {syncStart.ElapsedMilliseconds}ms");
        Console.WriteLine($"❌ El thread estuvo BLOQUEADO todo ese tiempo\n");
        
        // Ahora con ASYNC
        Console.WriteLine("🟢 ASYNC (NO BLOQUEA): Ejecutando 3 queries...");
        var asyncStart = Stopwatch.StartNew();
        
        var booksAsync1 = await _context.Books.ToListAsync();  // LIBERA thread
        Console.WriteLine($"  Query 1 async completada - Thread fue LIBERADO durante la espera");
        
        var booksAsync2 = await _context.Books.ToListAsync();  // LIBERA thread
        Console.WriteLine($"  Query 2 async completada - Thread fue LIBERADO durante la espera");
        
        var booksAsync3 = await _context.Books.ToListAsync();  // LIBERA thread
        Console.WriteLine($"  Query 3 async completada - Thread fue LIBERADO durante la espera");
        
        asyncStart.Stop();
        Console.WriteLine($"⏱️  Total ASYNC: {asyncStart.ElapsedMilliseconds}ms");
        Console.WriteLine($"✅ El thread pudo hacer otras cosas durante la espera\n");
        
        Console.WriteLine("📊 CONCLUSIÓN:");
        Console.WriteLine("  • SYNC: Thread bloqueado = No puede procesar otras peticiones");
        Console.WriteLine("  • ASYNC: Thread liberado = Puede procesar 100+ peticiones con pocos threads");
        Console.WriteLine("========================================\n");
        
        Assert.NotEmpty(booksAsync1);
    }
    
    /// <summary>
    /// DEMO: Simula una API web con múltiples usuarios
    /// </summary>
    [Fact]
    public async Task Demo_APIWeb_SyncVsAsync_MultiUsuarios()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("SIMULACIÓN: API Web con 5 usuarios");
        Console.WriteLine("========================================\n");
        
        // ESCENARIO 1: Todos usan endpoint SYNC
        Console.WriteLine("🔴 ESCENARIO 1: Endpoint SYNC");
        Console.WriteLine("Usuario 1 llega → Thread A BLOQUEADO esperando BD (1 seg)");
        Console.WriteLine("Usuario 2 llega → Thread B BLOQUEADO esperando BD (1 seg)");
        Console.WriteLine("Usuario 3 llega → Thread C BLOQUEADO esperando BD (1 seg)");
        Console.WriteLine("Usuario 4 llega → Thread D BLOQUEADO esperando BD (1 seg)");
        Console.WriteLine("Usuario 5 llega → Thread E BLOQUEADO esperando BD (1 seg)");
        Console.WriteLine("Resultado: Se necesitan 5 threads bloqueados simultáneamente\n");
        
        // ESCENARIO 2: Todos usan endpoint ASYNC
        Console.WriteLine("🟢 ESCENARIO 2: Endpoint ASYNC");
        Console.WriteLine("Usuario 1 llega → Thread A inicia query y SE LIBERA");
        Console.WriteLine("Usuario 2 llega → Thread A (mismo!) inicia query y SE LIBERA");
        Console.WriteLine("Usuario 3 llega → Thread A (mismo!) inicia query y SE LIBERA");
        Console.WriteLine("Usuario 4 llega → Thread B inicia query y SE LIBERA");
        Console.WriteLine("Usuario 5 llega → Thread B (mismo!) inicia query y SE LIBERA");
        Console.WriteLine("Resultado: Solo necesitas 2 threads para 5 usuarios!\n");
        
        Console.WriteLine("📊 DIFERENCIA:");
        Console.WriteLine("  SYNC:  5 usuarios = 5 threads bloqueados");
        Console.WriteLine("  ASYNC: 5 usuarios = 2 threads (el resto del tiempo están libres)");
        Console.WriteLine("========================================\n");
        
        // Simular queries async
        var tasks = new List<Task<List<Book>>>();
        for (int i = 1; i <= 5; i++)
        {
            var task = _context.Books.ToListAsync();
            tasks.Add(task);
            Console.WriteLine($"Usuario {i}: Query iniciada, thread liberado");
        }
        
        var results = await Task.WhenAll(tasks);
        Console.WriteLine($"\n✅ Todas las queries completadas. {results.Length} usuarios atendidos");
        
        Assert.Equal(5, results.Length);
    }
    
    #endregion
    
    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
