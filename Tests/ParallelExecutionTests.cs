using Microsoft.EntityFrameworkCore;
using EFCoreTestProject.Data;
using EFCoreTestProject.Models;
using System.Diagnostics;

namespace EFCoreTestProject.Tests;

/// <summary>
/// Tests demonstrating Parallel Execution patterns in EF Core
/// </summary>
public class ParallelExecutionTests : IDisposable
{
    private readonly LibraryContext _context;
    
    public ParallelExecutionTests()
    {
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .Options;
            
        _context = new LibraryContext(options);
        _context.Database.EnsureCreated();
    }
    
    #region Parallel Query Execution
    
    [Fact]
    public async Task ParallelAsync_MultipleIndependentQueries_ExecuteConcurrently()
    {
        // Execute multiple independent queries in parallel using Task.WhenAll
        var stopwatch = Stopwatch.StartNew();
        
        var booksTask = _context.Books.ToListAsync();
        var authorsTask = _context.Authors.ToListAsync();
        var categoriesTask = _context.Categories.ToListAsync();
        var reviewsTask = _context.Reviews.ToListAsync();
        
        // Wait for all tasks to complete
        await Task.WhenAll(booksTask, authorsTask, categoriesTask, reviewsTask);
        
        stopwatch.Stop();
        
        var books = await booksTask;
        var authors = await authorsTask;
        var categories = await categoriesTask;
        var reviews = await reviewsTask;
        
        Assert.NotEmpty(books);
        Assert.NotEmpty(authors);
        Assert.NotEmpty(categories);
        Assert.NotEmpty(reviews);
        
        Console.WriteLine($"Parallel execution completed in {stopwatch.ElapsedMilliseconds}ms");
    }
    
    [Fact]
    public async Task ParallelAsync_MultipleContextInstances_SafeParallelExecution()
    {
        // IMPORTANT: Each parallel operation should use its own DbContext instance
        // DbContext is NOT thread-safe
        
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: _context.Database.GetDbConnection().Database)
            .Options;
        
        var tasks = Enumerable.Range(1, 5).Select(async i =>
        {
            // Create a new context for each parallel operation
            using var context = new LibraryContext(options);
            var books = await context.Books.Where(b => b.BookId == i).ToListAsync();
            return new { TaskId = i, BookCount = books.Count };
        });
        
        var results = await Task.WhenAll(tasks);
        
        Assert.Equal(5, results.Length);
        Assert.All(results, r => Assert.True(r.BookCount <= 1));
    }
    
    [Fact]
    public async Task ParallelAsync_ProcessingWithTaskWhenAll()
    {
        var books = await _context.Books.ToListAsync();
        
        // Process each book in parallel (for expensive operations)
        var processingTasks = books.Select(async book =>
        {
            // Simulate expensive processing
            await Task.Delay(10);
            return new
            {
                book.BookId,
                book.Title,
                ProcessedAt = DateTime.Now,
                WordCount = book.Title.Split(' ').Length
            };
        });
        
        var processedBooks = await Task.WhenAll(processingTasks);
        
        Assert.Equal(books.Count, processedBooks.Length);
        Assert.All(processedBooks, pb => Assert.True(pb.WordCount > 0));
    }
    
    [Fact]
    public async Task ParallelAsync_AggregationQueries_ExecuteConcurrently()
    {
        var stopwatch = Stopwatch.StartNew();
        
        // Execute multiple aggregation queries in parallel
        var totalBooksTask = _context.Books.CountAsync();
        var averagePriceTask = _context.Books.AverageAsync(b => b.Price);
        var maxPageCountTask = _context.Books.MaxAsync(b => b.PageCount);
        var minPublishDateTask = _context.Books.MinAsync(b => b.PublishedDate);
        
        await Task.WhenAll(totalBooksTask, averagePriceTask, maxPageCountTask, minPublishDateTask);
        
        stopwatch.Stop();
        
        Assert.True(await totalBooksTask > 0);
        Assert.True(await averagePriceTask > 0);
        Assert.True(await maxPageCountTask > 0);
        Assert.NotEqual(default(DateTime), await minPublishDateTask);
        
        Console.WriteLine($"Parallel aggregations completed in {stopwatch.ElapsedMilliseconds}ms");
    }
    
    #endregion
    
    #region Parallel.ForEach Examples
    
    [Fact]
    public void ParallelForEach_ProcessBooksInParallel()
    {
        var books = _context.Books.ToList();
        
        var processedBooks = new System.Collections.Concurrent.ConcurrentBag<string>();
        
        // Use Parallel.ForEach for CPU-bound operations
        Parallel.ForEach(books, book =>
        {
            // Simulate CPU-intensive processing
            var processed = $"{book.Title} - Processed by Thread {Environment.CurrentManagedThreadId}";
            processedBooks.Add(processed);
        });
        
        Assert.Equal(books.Count, processedBooks.Count);
    }
    
    [Fact]
    public void ParallelForEach_WithMaxDegreeOfParallelism()
    {
        var books = _context.Books.ToList();
        
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = 3 // Limit to 3 concurrent threads
        };
        
        var processedCount = 0;
        var lockObject = new object();
        
        Parallel.ForEach(books, options, book =>
        {
            // Simulate processing
            Thread.Sleep(10);
            
            lock (lockObject)
            {
                processedCount++;
            }
        });
        
        Assert.Equal(books.Count, processedCount);
    }
    
    #endregion
    
    #region PLINQ (Parallel LINQ) Examples
    
    [Fact]
    public void PLINQ_ProcessBooksInParallel()
    {
        var books = _context.Books.ToList();
        
        // Use PLINQ to process data in parallel
        var expensiveBooks = books
            .AsParallel()
            .Where(b => b.Price > 15.00m)
            .Select(b => new
            {
                b.Title,
                b.Price,
                ThreadId = Environment.CurrentManagedThreadId
            })
            .ToList();
        
        Assert.NotEmpty(expensiveBooks);
        Assert.All(expensiveBooks, book => Assert.True(book.Price > 15.00m));
    }
    
    [Fact]
    public void PLINQ_AggregationWithParallelism()
    {
        var books = _context.Books.ToList();
        
        // Parallel sum calculation
        var totalPrice = books
            .AsParallel()
            .Sum(b => b.Price);
        
        var sequentialTotal = books.Sum(b => b.Price);
        
        Assert.Equal(sequentialTotal, totalPrice);
    }
    
    [Fact]
    public void PLINQ_GroupingWithParallelism()
    {
        var books = _context.Books.Include(b => b.Author).ToList();
        
        // Parallel grouping
        var booksByCountry = books
            .AsParallel()
            .GroupBy(b => b.Author.Country)
            .Select(g => new
            {
                Country = g.Key,
                BookCount = g.Count(),
                AveragePrice = g.Average(b => b.Price)
            })
            .ToList();
        
        Assert.NotEmpty(booksByCountry);
    }
    
    [Fact]
    public void PLINQ_OrderedParallelProcessing()
    {
        var books = _context.Books.ToList();
        
        // Parallel processing while maintaining order
        var orderedResults = books
            .AsParallel()
            .AsOrdered() // Maintain original order
            .Select((b, index) => new
            {
                Index = index,
                b.Title,
                ThreadId = Environment.CurrentManagedThreadId
            })
            .ToList();
        
        Assert.Equal(books.Count, orderedResults.Count);
        
        // Verify order is maintained
        for (int i = 0; i < orderedResults.Count; i++)
        {
            Assert.Equal(i, orderedResults[i].Index);
        }
    }
    
    #endregion
    
    #region Concurrent Collections with EF Core
    
    [Fact]
    public async Task ConcurrentBag_CollectResultsFromParallelQueries()
    {
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: _context.Database.GetDbConnection().Database)
            .Options;
        
        var results = new System.Collections.Concurrent.ConcurrentBag<Book>();
        
        var bookIds = new[] { 1, 2, 3, 4, 5 };
        
        var tasks = bookIds.Select(async id =>
        {
            using var context = new LibraryContext(options);
            var book = await context.Books.FindAsync(id);
            if (book != null)
            {
                results.Add(book);
            }
        });
        
        await Task.WhenAll(tasks);
        
        Assert.Equal(5, results.Count);
    }
    
    [Fact]
    public async Task ConcurrentDictionary_AggregateDataFromParallelQueries()
    {
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: _context.Database.GetDbConnection().Database)
            .Options;
        
        var authorBookCounts = new System.Collections.Concurrent.ConcurrentDictionary<int, int>();
        
        var authorIds = await _context.Authors.Select(a => a.AuthorId).ToListAsync();
        
        var tasks = authorIds.Select(async authorId =>
        {
            using var context = new LibraryContext(options);
            var bookCount = await context.Books.CountAsync(b => b.AuthorId == authorId);
            authorBookCounts.TryAdd(authorId, bookCount);
        });
        
        await Task.WhenAll(tasks);
        
        Assert.Equal(authorIds.Count, authorBookCounts.Count);
        Assert.All(authorBookCounts, kvp => Assert.True(kvp.Value >= 0));
    }
    
    #endregion
    
    #region Task.WhenAny and Cancellation
    
    [Fact]
    public async Task TaskWhenAny_FirstQueryToComplete()
    {
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: _context.Database.GetDbConnection().Database)
            .Options;
        
        // Create multiple query tasks
        var task1 = Task.Run(async () =>
        {
            using var context = new LibraryContext(options);
            await Task.Delay(50);
            return await context.Books.Where(b => b.AuthorId == 1).ToListAsync();
        });
        
        var task2 = Task.Run(async () =>
        {
            using var context = new LibraryContext(options);
            await Task.Delay(20);
            return await context.Books.Where(b => b.AuthorId == 2).ToListAsync();
        });
        
        var task3 = Task.Run(async () =>
        {
            using var context = new LibraryContext(options);
            await Task.Delay(100);
            return await context.Books.Where(b => b.AuthorId == 3).ToListAsync();
        });
        
        // Get the first task to complete
        var completedTask = await Task.WhenAny(task1, task2, task3);
        var firstResult = await completedTask;
        
        Assert.NotNull(firstResult);
        
        // Wait for all to complete
        await Task.WhenAll(task1, task2, task3);
    }
    
    [Fact]
    public async Task CancellationToken_CancelLongRunningQuery()
    {
        var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromMilliseconds(100));
        
        try
        {
            // Simulate a long-running query
            var books = await _context.Books
                .Where(b => b.Price > 0)
                .ToListAsync(cts.Token);
            
            // If query completes before cancellation
            Assert.NotNull(books);
        }
        catch (OperationCanceledException)
        {
            // Query was cancelled - this is expected behavior
            Assert.True(cts.Token.IsCancellationRequested);
        }
    }
    
    [Fact]
    public async Task CancellationToken_ParallelQueriesWithCancellation()
    {
        var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromMilliseconds(500));
        
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: _context.Database.GetDbConnection().Database)
            .Options;
        
        try
        {
            var tasks = Enumerable.Range(1, 10).Select(async i =>
            {
                using var context = new LibraryContext(options);
                await Task.Delay(i * 100, cts.Token); // Simulate varying delays
                return await context.Books.ToListAsync(cts.Token);
            });
            
            var results = await Task.WhenAll(tasks);
            
            // Some tasks may complete before cancellation
            Assert.NotNull(results);
        }
        catch (OperationCanceledException)
        {
            // Some tasks were cancelled
            Assert.True(cts.Token.IsCancellationRequested);
        }
    }
    
    #endregion
    
    #region DataFlow and Producer-Consumer Pattern
    
    [Fact]
    public async Task ProducerConsumer_ProcessBooksInPipeline()
    {
        var books = await _context.Books.ToListAsync();
        
        var channel = System.Threading.Channels.Channel.CreateUnbounded<Book>();
        
        // Producer task
        var producerTask = Task.Run(async () =>
        {
            foreach (var book in books)
            {
                await channel.Writer.WriteAsync(book);
                await Task.Delay(10); // Simulate production delay
            }
            channel.Writer.Complete();
        });
        
        // Consumer task
        var processedBooks = new List<string>();
        var consumerTask = Task.Run(async () =>
        {
            await foreach (var book in channel.Reader.ReadAllAsync())
            {
                // Process each book
                var processed = $"{book.Title} - ${book.Price:F2}";
                processedBooks.Add(processed);
                await Task.Delay(5); // Simulate processing
            }
        });
        
        await Task.WhenAll(producerTask, consumerTask);
        
        Assert.Equal(books.Count, processedBooks.Count);
    }
    
    #endregion
    
    #region Performance Comparison
    
    [Fact]
    public async Task PerformanceComparison_SequentialVsParallel()
    {
        // Sequential execution
        var sequentialStopwatch = Stopwatch.StartNew();
        
        var books1 = await _context.Books.ToListAsync();
        var authors1 = await _context.Authors.ToListAsync();
        var categories1 = await _context.Categories.ToListAsync();
        var reviews1 = await _context.Reviews.ToListAsync();
        
        sequentialStopwatch.Stop();
        
        // Parallel execution
        var parallelStopwatch = Stopwatch.StartNew();
        
        var booksTask = _context.Books.ToListAsync();
        var authorsTask = _context.Authors.ToListAsync();
        var categoriesTask = _context.Categories.ToListAsync();
        var reviewsTask = _context.Reviews.ToListAsync();
        
        await Task.WhenAll(booksTask, authorsTask, categoriesTask, reviewsTask);
        
        parallelStopwatch.Stop();
        
        Console.WriteLine($"Sequential: {sequentialStopwatch.ElapsedMilliseconds}ms");
        Console.WriteLine($"Parallel: {parallelStopwatch.ElapsedMilliseconds}ms");
        
        // Verify data consistency
        Assert.Equal(books1.Count, (await booksTask).Count);
        Assert.Equal(authors1.Count, (await authorsTask).Count);
    }
    
    #endregion
    
    #region DEMO: Por qué DbContext NO es Thread-Safe
    
    /// <summary>
    /// ❌ DEMO: Esto PUEDE FALLAR - Compartir DbContext entre threads
    /// </summary>
    [Fact]
    public async Task Demo_CompartirDbContext_PELIGROSO()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("❌ PELIGRO: Compartiendo DbContext entre threads");
        Console.WriteLine("========================================\n");
        
        try
        {
            // ❌ MAL: Compartir el mismo _context entre múltiples threads
            var tasks = Enumerable.Range(1, 10).Select(async i =>
            {
                // Todos los threads usan el MISMO _context
                Console.WriteLine($"Thread {i}: Intentando usar _context compartido...");
                
                // Esto PUEDE causar problemas:
                // - InvalidOperationException
                // - Datos corruptos
                // - Race conditions
                var books = await _context.Books.ToListAsync();
                
                Console.WriteLine($"Thread {i}: ✓ Completado (pero NO es seguro!)");
                return books.Count;
            });
            
            var results = await Task.WhenAll(tasks);
            
            Console.WriteLine("\n⚠️  Los tests pasaron, pero esto NO es seguro!");
            Console.WriteLine("En una aplicación real con SQL Server:");
            Console.WriteLine("  • Puede lanzar InvalidOperationException");
            Console.WriteLine("  • Puede corromper el ChangeTracker");
            Console.WriteLine("  • Puede causar deadlocks");
            Console.WriteLine("  • NO ES THREAD-SAFE!\n");
            
            Console.WriteLine("========================================\n");
            
            Assert.NotEmpty(results);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n💥 ERROR (esperado): {ex.GetType().Name}");
            Console.WriteLine($"Mensaje: {ex.Message}\n");
            Console.WriteLine("Esto demuestra por qué DbContext NO es thread-safe!");
            Console.WriteLine("========================================\n");
            
            // En este test, aceptamos tanto éxito como fallo
            // porque demuestra que es IMPREDECIBLE
            Assert.True(true);
        }
    }
    
    /// <summary>
    /// ✅ DEMO: La forma CORRECTA - Crear un DbContext por thread
    /// </summary>
    [Fact]
    public async Task Demo_ContextPorThread_CORRECTO()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("✅ CORRECTO: DbContext nuevo por cada thread");
        Console.WriteLine("========================================\n");
        
        // Crear options con el mismo nombre de base de datos
        var dbName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        
        // Asegurarse de que la base de datos tenga datos
        using (var setupContext = new LibraryContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
        }
        
        var tasks = Enumerable.Range(1, 10).Select(async i =>
        {
            // ✅ BIEN: Cada thread tiene su PROPIO context
            using var context = new LibraryContext(options);
            
            Console.WriteLine($"Thread {i}: Usando su propio DbContext");
            
            var books = await context.Books.ToListAsync();
            
            Console.WriteLine($"Thread {i}: ✓ Completado de forma SEGURA");
            
            return books.Count;
        });
        
        var results = await Task.WhenAll(tasks);
        
        Console.WriteLine("\n✅ Todos los threads completados exitosamente!");
        Console.WriteLine($"   {results.Length} threads ejecutados en paralelo");
        Console.WriteLine("   Cada uno con su propio DbContext");
        Console.WriteLine("   Thread-safe y sin problemas!\n");
        Console.WriteLine("========================================\n");
        
        Assert.Equal(10, results.Length);
        Assert.All(results, count => Assert.True(count > 0));
    }
    
    /// <summary>
    /// 🔍 DEMO: Qué pasa internamente con el ChangeTracker
    /// </summary>
    [Fact]
    public async Task Demo_ChangeTracker_PorQueNoEsThreadSafe()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("🔍 EXPLICACIÓN: Por qué DbContext NO es thread-safe");
        Console.WriteLine("========================================\n");
        
        Console.WriteLine("DbContext mantiene estado interno:");
        Console.WriteLine("  1. ChangeTracker - rastrea entidades modificadas");
        Console.WriteLine("  2. Connection - conexión a la base de datos");
        Console.WriteLine("  3. Cache - entidades ya cargadas\n");
        
        Console.WriteLine("❌ Si compartes el DbContext entre threads:");
        
        // Obtener las options
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .Options;
        
        using var sharedContext = new LibraryContext(options);
        await sharedContext.Database.EnsureCreatedAsync();
        
        Console.WriteLine($"\n  Antes: ChangeTracker tiene {sharedContext.ChangeTracker.Entries().Count()} entidades");
        
        // Simular operaciones concurrentes (esto es peligroso!)
        var book1 = await sharedContext.Books.FirstAsync();
        Console.WriteLine($"  Thread 1 carga Book ID {book1.BookId}");
        
        var book2 = await sharedContext.Books.Skip(1).FirstAsync();
        Console.WriteLine($"  Thread 2 carga Book ID {book2.BookId}");
        
        Console.WriteLine($"  Después: ChangeTracker tiene {sharedContext.ChangeTracker.Entries().Count()} entidades");
        
        // Modificar desde "dos threads" (simulado)
        book1.Price = 100;
        book2.Price = 200;
        
        Console.WriteLine("\n  Thread 1 modifica Price = 100");
        Console.WriteLine("  Thread 2 modifica Price = 200");
        Console.WriteLine($"  ChangeTracker rastrea {sharedContext.ChangeTracker.Entries().Count(e => e.State == EntityState.Modified)} modificaciones");
        
        Console.WriteLine("\n💥 PROBLEMA:");
        Console.WriteLine("   • El ChangeTracker NO está diseñado para concurrencia");
        Console.WriteLine("   • Puede perder cambios");
        Console.WriteLine("   • Puede guardar datos incorrectos");
        Console.WriteLine("   • SaveChanges() puede fallar o corromper datos\n");
        
        Console.WriteLine("✅ SOLUCIÓN:");
        Console.WriteLine("   • Cada thread = su propio DbContext");
        Console.WriteLine("   • Cada DbContext = su propio ChangeTracker");
        Console.WriteLine("   • No hay conflictos entre threads");
        Console.WriteLine("========================================\n");
        
        Assert.True(sharedContext.ChangeTracker.Entries().Any());
    }
    
    /// <summary>
    /// 📊 DEMO: Comparación de rendimiento - Compartido vs Individual
    /// </summary>
    [Fact]
    public async Task Demo_ComparacionRendimiento_SharedVsIndividual()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("📊 COMPARACIÓN: DbContext compartido vs individual");
        Console.WriteLine("========================================\n");
        
        var dbName = Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        
        // Setup data
        using (var setupContext = new LibraryContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
        }
        
        // Escenario 1: DbContext individual (CORRECTO)
        Console.WriteLine("🟢 Escenario 1: DbContext individual por thread");
        var sw1 = Stopwatch.StartNew();
        
        var tasks1 = Enumerable.Range(1, 20).Select(async i =>
        {
            using var context = new LibraryContext(options);
            return await context.Books.ToListAsync();
        });
        
        var results1 = await Task.WhenAll(tasks1);
        sw1.Stop();
        
        Console.WriteLine($"   ✅ Completado: {sw1.ElapsedMilliseconds}ms");
        Console.WriteLine($"   ✅ Seguro: SÍ");
        Console.WriteLine($"   ✅ Threads: 20 contextos individuales\n");
        
        // Escenario 2: DbContext compartido (PELIGROSO pero más rápido en InMemory)
        Console.WriteLine("🔴 Escenario 2: DbContext compartido (PELIGROSO)");
        var sw2 = Stopwatch.StartNew();
        
        // Crear un contexto compartido para este escenario
        using var sharedContext = new LibraryContext(options);
        
        var tasks2 = Enumerable.Range(1, 20).Select(async i =>
        {
            // ❌ PELIGROSO: Todos usan el mismo sharedContext
            return await sharedContext.Books.ToListAsync();
        });
        
        var results2 = await Task.WhenAll(tasks2);
        sw2.Stop();
        
        Console.WriteLine($"   ⚠️  Completado: {sw2.ElapsedMilliseconds}ms");
        Console.WriteLine($"   ❌ Seguro: NO");
        Console.WriteLine($"   ❌ Threads: 1 contexto compartido (PELIGROSO!)\n");
        
        Console.WriteLine("📊 CONCLUSIÓN:");
        Console.WriteLine($"   Diferencia de tiempo: {Math.Abs(sw1.ElapsedMilliseconds - sw2.ElapsedMilliseconds)}ms");
        Console.WriteLine("\n   ⚠️  Aunque compartir sea más rápido en InMemory,");
        Console.WriteLine("   ❌ En SQL Server real causará ERRORES y CORRUPCIÓN");
        Console.WriteLine("   ✅ SIEMPRE usa DbContext individual por thread");
        Console.WriteLine("========================================\n");
        
        Assert.Equal(results1.Length, results2.Length);
    }
    
    #endregion
    
    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
