using Microsoft.EntityFrameworkCore;
using EFCoreTestProject.Data;
using EFCoreTestProject.Models;

namespace EFCoreTestProject.Tests;

/// <summary>
/// Tests demonstrating Client-Side vs Server-Side evaluation in LINQ
/// </summary>
public class ClientVsServerEvaluationTests : IDisposable
{
    private readonly LibraryContext _context;
    
    public ClientVsServerEvaluationTests()
    {
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information)
            .Options;
            
        _context = new LibraryContext(options);
        _context.Database.EnsureCreated();
    }
    
    [Fact]
    public void ServerSideEvaluation_SimpleFilter_ExecutesOnDatabase()
    {
        // SERVER-SIDE: This filter is translated to SQL and executed on the database
        // SQL: SELECT * FROM Books WHERE Price > 15.00
        var expensiveBooks = _context.Books
            .Where(b => b.Price > 15.00m)
            .ToList();
            
        Assert.NotEmpty(expensiveBooks);
        Assert.All(expensiveBooks, book => Assert.True(book.Price > 15.00m));
    }
    
    [Fact]
    public void ClientSideEvaluation_ComputedProperty_ExecutesInMemory()
    {
        // CLIENT-SIDE: FullName is a computed property that cannot be translated to SQL
        // EF Core will load all authors and then filter in memory
        var authors = _context.Authors
            .AsEnumerable() // Force client-side evaluation
            .Where(a => a.FullName.Contains("García"))
            .ToList();
            
        Assert.NotEmpty(authors);
        Assert.All(authors, author => Assert.Contains("García", author.FullName));
    }
    
    [Fact]
    public void ServerSideEvaluation_NavigationProperty_EagerLoading()
    {
        // SERVER-SIDE: Include translates to SQL JOIN
        // SQL: SELECT * FROM Books INNER JOIN Authors ON Books.AuthorId = Authors.AuthorId
        var booksWithAuthors = _context.Books
            .Include(b => b.Author)
            .Where(b => b.Author.Country == "Colombia")
            .ToList();
            
        Assert.NotEmpty(booksWithAuthors);
        Assert.All(booksWithAuthors, book => Assert.Equal("Colombia", book.Author.Country));
    }
    
    [Fact]
    public void ClientSideEvaluation_CustomMethod_NotTranslatable()
    {
        // CLIENT-SIDE: Custom methods cannot be translated to SQL
        var recentBooks = _context.Books
            .AsEnumerable() // Force client evaluation
            .Where(b => IsRecentBook(b.PublishedDate))
            .ToList();
            
        // Verify results
        Assert.NotEmpty(recentBooks);
    }
    
    private bool IsRecentBook(DateTime publishedDate)
    {
        return publishedDate.Year >= 1980;
    }
    
    [Fact]
    public void ServerSideEvaluation_Aggregation_ExecutesOnDatabase()
    {
        // SERVER-SIDE: Aggregation functions are translated to SQL
        // SQL: SELECT AVG(Price) FROM Books
        var averagePrice = _context.Books.Average(b => b.Price);
        
        Assert.True(averagePrice > 0);
    }
    
    [Fact]
    public void MixedEvaluation_DemonstratesDifference()
    {
        // SERVER-SIDE: Initial query and filtering
        var query = _context.Books
            .Where(b => b.PageCount > 200);
        
        // At this point, no database query has been executed (deferred execution)
        
        // CLIENT-SIDE: Applying a computed property filter forces client evaluation
        var result = query
            .AsEnumerable()
            .Where(b => b.Title.Split(' ').Length > 3)
            .ToList();
            
        // The first Where executed on server, the second on client
        Assert.NotNull(result);
    }
    
    [Fact]
    public void ServerSideEvaluation_ComplexJoin_WithMultipleIncludes()
    {
        // SERVER-SIDE: Multiple includes create multiple JOINs
        var booksWithAllData = _context.Books
            .Include(b => b.Author)
            .Include(b => b.Categories)
            .Include(b => b.Reviews)
            .Where(b => b.Reviews.Any(r => r.Rating >= 4))
            .ToList();
            
        Assert.NotEmpty(booksWithAllData);
        Assert.All(booksWithAllData, book =>
        {
            Assert.NotNull(book.Author);
            Assert.True(book.Reviews.Any(r => r.Rating >= 4));
        });
    }
    
    [Fact]
    public void ServerSideEvaluation_GroupBy_ExecutesOnDatabase()
    {
        // SERVER-SIDE: GROUP BY is translated to SQL
        var booksByAuthor = _context.Books
            .GroupBy(b => b.AuthorId)
            .Select(g => new
            {
                AuthorId = g.Key,
                BookCount = g.Count(),
                AveragePrice = g.Average(b => b.Price)
            })
            .ToList();
            
        Assert.NotEmpty(booksByAuthor);
        Assert.All(booksByAuthor, group => Assert.True(group.BookCount > 0));
    }
    
    [Fact]
    public void ClientSideEvaluation_StringManipulation_Complex()
    {
        // CLIENT-SIDE: Complex string operations that can't be translated
        var formattedBooks = _context.Books
            .AsEnumerable()
            .Select(b => new
            {
                b.BookId,
                FormattedTitle = $"{b.Title.ToUpper()} - ${b.Price:F2}",
                TitleWords = b.Title.Split(' ').Length
            })
            .Where(x => x.TitleWords >= 3)
            .ToList();
            
        Assert.NotEmpty(formattedBooks);
    }
    
    [Fact]
    public void ServerSideEvaluation_SubqueryInWhere()
    {
        // SERVER-SIDE: Subquery is translated to SQL
        var prolificAuthors = _context.Authors
            .Where(a => _context.Books.Count(b => b.AuthorId == a.AuthorId) > 1)
            .ToList();
            
        Assert.NotEmpty(prolificAuthors);
        Assert.All(prolificAuthors, author =>
        {
            var bookCount = _context.Books.Count(b => b.AuthorId == author.AuthorId);
            Assert.True(bookCount > 1);
        });
    }
    
    #region DEMO: Deferred vs Immediate Execution
    
    /// <summary>
    /// 🎯 DEMO: Deferred Execution - La query NO se ejecuta hasta que la iteras
    /// </summary>
    [Fact]
    public void Demo_DeferredExecution_QueryNoSeEjecutaInmediatamente()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("🎯 DEFERRED EXECUTION (Ejecución Diferida)");
        Console.WriteLine("========================================\n");
        
        Console.WriteLine("Paso 1: Definir la query");
        IQueryable<Book> query = _context.Books
            .Where(b => b.Price > 15.00m)
            .OrderBy(b => b.Title);
        
        Console.WriteLine("✓ Query definida");
        Console.WriteLine("⚠️  IMPORTANTE: La BD NO ha sido consultada aún!");
        Console.WriteLine("   La query es solo una EXPRESIÓN, no un resultado\n");
        
        Console.WriteLine("Paso 2: Modificar más la query (TODAVÍA no se ejecuta)");
        query = query.Take(3);
        
        Console.WriteLine("✓ Query modificada con Take(3)");
        Console.WriteLine("⚠️  TODAVÍA no se ha ejecutado en la BD!\n");
        
        Console.WriteLine("Paso 3: AHORA SÍ ejecutar con ToList()");
        var results = query.ToList();
        
        Console.WriteLine("✓ ToList() ejecutó la query en la BD");
        Console.WriteLine($"✓ Se obtuvieron {results.Count} resultados");
        Console.WriteLine($"✓ SQL generado y enviado AHORA\n");
        
        Console.WriteLine("📊 CONCLUSIÓN:");
        Console.WriteLine("   • La query se ejecuta CUANDO la necesitas");
        Console.WriteLine("   • Puedes construir queries complejas paso a paso");
        Console.WriteLine("   • La BD solo se consulta al llamar ToList/ToArray/First/etc.");
        Console.WriteLine("========================================\n");
        
        Assert.True(results.Count <= 3);
    }
    
    /// <summary>
    /// ⚡ DEMO: Immediate Execution - Se ejecuta INMEDIATAMENTE
    /// </summary>
    [Fact]
    public void Demo_ImmediateExecution_SeEjecutaInmediatamente()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("⚡ IMMEDIATE EXECUTION (Ejecución Inmediata)");
        Console.WriteLine("========================================\n");
        
        Console.WriteLine("Métodos que ejecutan INMEDIATAMENTE:");
        Console.WriteLine("  • ToList()");
        Console.WriteLine("  • ToArray()");
        Console.WriteLine("  • First() / FirstOrDefault()");
        Console.WriteLine("  • Single() / SingleOrDefault()");
        Console.WriteLine("  • Count()");
        Console.WriteLine("  • Any()");
        Console.WriteLine("  • Sum() / Average() / Min() / Max()\n");
        
        Console.WriteLine("Ejemplo 1: Count() ejecuta INMEDIATAMENTE");
        var count = _context.Books
            .Where(b => b.Price > 15.00m)
            .Count();  // 💥 Query ejecutada AQUÍ
        
        Console.WriteLine($"✓ Count = {count} (ejecutado inmediatamente)\n");
        
        Console.WriteLine("Ejemplo 2: First() ejecuta INMEDIATAMENTE");
        var firstBook = _context.Books
            .OrderBy(b => b.Title)
            .First();  // 💥 Query ejecutada AQUÍ
        
        Console.WriteLine($"✓ First book: {firstBook.Title} (ejecutado inmediatamente)\n");
        
        Console.WriteLine("Ejemplo 3: ToList() ejecuta INMEDIATAMENTE");
        var books = _context.Books
            .Where(b => b.PageCount > 200)
            .ToList();  // 💥 Query ejecutada AQUÍ
        
        Console.WriteLine($"✓ {books.Count} books cargados (ejecutado inmediatamente)\n");
        
        Console.WriteLine("📊 CONCLUSIÓN:");
        Console.WriteLine("   • Estos métodos ejecutan la query INMEDIATAMENTE");
        Console.WriteLine("   • La BD se consulta en el momento que los llamas");
        Console.WriteLine("   • Obtienes los resultados de inmediato");
        Console.WriteLine("========================================\n");
        
        Assert.True(count >= 0);
        Assert.NotNull(firstBook);
        Assert.NotEmpty(books);
    }
    
    /// <summary>
    /// 🔄 DEMO: Comparación lado a lado - Deferred vs Immediate
    /// </summary>
    [Fact]
    public void Demo_ComparacionDeferredVsImmediate()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("🔄 COMPARACIÓN: Deferred vs Immediate");
        Console.WriteLine("========================================\n");
        
        Console.WriteLine("🟦 DEFERRED (Diferida):");
        Console.WriteLine("   var query = _context.Books.Where(...);\n");
        Console.WriteLine("   ❌ NO se ejecuta aquí");
        Console.WriteLine("   ✅ Solo define la query");
        Console.WriteLine("   ✅ Puedes seguir modificándola");
        Console.WriteLine("   ✅ Ejecuta cuando llamas ToList/First/etc.\n");
        
        var deferredQuery = _context.Books
            .Where(b => b.Price > 15.00m);
        
        Console.WriteLine("   Estado: Query definida pero NO ejecutada");
        Console.WriteLine("   Tipo: IQueryable<Book>");
        Console.WriteLine($"   Ejecutada: NO\n");
        
        Console.WriteLine("🟩 IMMEDIATE (Inmediata):");
        Console.WriteLine("   var books = _context.Books.Where(...).ToList();\n");
        Console.WriteLine("   ✅ Se ejecuta INMEDIATAMENTE");
        Console.WriteLine("   ✅ Obtienes los datos al instante");
        Console.WriteLine("   ❌ No puedes modificar la query después");
        Console.WriteLine("   ❌ Los datos ya están en memoria\n");
        
        var immediateResult = _context.Books
            .Where(b => b.Price > 15.00m)
            .ToList();  // Se ejecuta AQUÍ
        
        Console.WriteLine($"   Estado: Query ejecutada, {immediateResult.Count} resultados");
        Console.WriteLine("   Tipo: List<Book>");
        Console.WriteLine($"   Ejecutada: SÍ\n");
        
        Console.WriteLine("📊 ¿CUÁNDO USAR CADA UNA?\n");
        
        Console.WriteLine("✅ Usa DEFERRED cuando:");
        Console.WriteLine("   • Construyes queries dinámicas");
        Console.WriteLine("   • Aplicas filtros condicionales");
        Console.WriteLine("   • Quieres optimizar la query antes de ejecutar");
        Console.WriteLine("   • Usas paginación (Skip/Take)\n");
        
        Console.WriteLine("✅ Usa IMMEDIATE cuando:");
        Console.WriteLine("   • Necesitas los datos AHORA");
        Console.WriteLine("   • Quieres trabajar con colecciones en memoria");
        Console.WriteLine("   • Ya no vas a modificar la query");
        Console.WriteLine("   • Necesitas contar o agregar datos");
        Console.WriteLine("========================================\n");
        
        Assert.NotNull(deferredQuery);
        Assert.NotEmpty(immediateResult);
    }
    
    /// <summary>
    /// ⚠️ DEMO: Peligros de Deferred Execution - Multiple Enumeration
    /// </summary>
    [Fact]
    public void Demo_PeligroDeferredExecution_MultipleEnumeration()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("⚠️ PELIGRO: Multiple Enumeration (Deferred)");
        Console.WriteLine("========================================\n");
        
        Console.WriteLine("❌ PROBLEMA: Query diferida ejecutada múltiples veces\n");
        
        // Query diferida
        var query = _context.Books.Where(b => b.Price > 15.00m);
        
        Console.WriteLine("var query = _context.Books.Where(...);\n");
        Console.WriteLine("// Primera enumeración");
        var count1 = query.Count();  // 💥 Se ejecuta la query
        Console.WriteLine($"var count1 = query.Count();  // BD consultada: {count1} resultados\n");
        
        Console.WriteLine("// Segunda enumeración");
        var count2 = query.Count();  // 💥 Se ejecuta la query OTRA VEZ
        Console.WriteLine($"var count2 = query.Count();  // BD consultada DE NUEVO: {count2} resultados\n");
        
        Console.WriteLine("// Tercera enumeración");
        var books = query.ToList();  // 💥 Se ejecuta la query UNA VEZ MÁS
        Console.WriteLine($"var books = query.ToList();  // BD consultada OTRA VEZ: {books.Count} resultados\n");
        
        Console.WriteLine("💥 RESULTADO: La BD fue consultada 3 VECES!\n");
        
        Console.WriteLine("✅ SOLUCIÓN: Usar ToList() una vez\n");
        
        var booksImmediate = _context.Books
            .Where(b => b.Price > 15.00m)
            .ToList();  // 💥 Se ejecuta UNA SOLA VEZ
        
        Console.WriteLine("var books = _context.Books.Where(...).ToList();\n");
        Console.WriteLine("// Ahora puedes usarlo múltiples veces");
        var countA = booksImmediate.Count;  // ✅ No consulta BD, solo cuenta en memoria
        Console.WriteLine($"var countA = books.Count;  // En memoria: {countA}\n");
        
        var countB = booksImmediate.Count;  // ✅ No consulta BD
        Console.WriteLine($"var countB = books.Count;  // En memoria: {countB}\n");
        
        var firstBook = booksImmediate.First();  // ✅ No consulta BD
        Console.WriteLine($"var first = books.First();  // En memoria: {firstBook.Title}\n");
        
        Console.WriteLine("✅ RESULTADO: La BD fue consultada 1 SOLA VEZ!\n");
        
        Console.WriteLine("📊 REGLA:");
        Console.WriteLine("   • Si vas a usar la query múltiples veces → ToList()");
        Console.WriteLine("   • Si solo la usas una vez → Deferred está bien");
        Console.WriteLine("========================================\n");
        
        Assert.Equal(count1, count2);
    }
    
    /// <summary>
    /// 🔧 DEMO: Query Dinámica con Deferred Execution
    /// </summary>
    [Fact]
    public void Demo_QueryDinamica_BeneficioDeferredExecution()
    {
        Console.WriteLine("\n========================================");
        Console.WriteLine("🔧 BENEFICIO: Queries Dinámicas (Deferred)");
        Console.WriteLine("========================================\n");
        
        Console.WriteLine("Construyendo query dinámica paso a paso:\n");
        
        // Inicio de la query
        var query = _context.Books.AsQueryable();
        Console.WriteLine("var query = _context.Books.AsQueryable();");
        Console.WriteLine("✓ Query base creada (NO ejecutada)\n");
        
        // Filtro condicional 1
        string? searchTitle = "Cien";
        if (!string.IsNullOrEmpty(searchTitle))
        {
            query = query.Where(b => b.Title.Contains(searchTitle));
            Console.WriteLine($"if (searchTitle != null) {{ query = query.Where(...Contains('{searchTitle}')); }}");
            Console.WriteLine("✓ Filtro de título agregado (NO ejecutada)\n");
        }
        
        // Filtro condicional 2
        decimal? minPrice = 10.00m;
        if (minPrice.HasValue)
        {
            query = query.Where(b => b.Price > minPrice.Value);
            Console.WriteLine($"if (minPrice != null) {{ query = query.Where(b => b.Price > {minPrice}); }}");
            Console.WriteLine("✓ Filtro de precio agregado (NO ejecutada)\n");
        }
        
        // Filtro condicional 3
        bool orderByTitle = true;
        if (orderByTitle)
        {
            query = query.OrderBy(b => b.Title);
            Console.WriteLine("if (orderByTitle) { query = query.OrderBy(b => b.Title); }");
            Console.WriteLine("✓ Ordenamiento agregado (NO ejecutada)\n");
        }
        
        // Paginación
        int pageSize = 5;
        int pageNumber = 1;
        query = query.Skip((pageNumber - 1) * pageSize).Take(pageSize);
        Console.WriteLine($"query = query.Skip({(pageNumber - 1) * pageSize}).Take({pageSize});");
        Console.WriteLine("✓ Paginación agregada (NO ejecutada)\n");
        
        Console.WriteLine("========================================");
        Console.WriteLine("🎯 AHORA SÍ: Ejecutar la query completa");
        Console.WriteLine("========================================\n");
        
        var results = query.ToList();  // 💥 TODA la query se ejecuta AQUÍ
        
        Console.WriteLine("var results = query.ToList();");
        Console.WriteLine($"✅ Query ejecutada: {results.Count} resultados\n");
        
        Console.WriteLine("📊 SQL GENERADO:");
        Console.WriteLine("   SELECT TOP(5) * FROM Books");
        Console.WriteLine($"   WHERE Title LIKE '%{searchTitle}%'");
        Console.WriteLine($"   AND Price > {minPrice}");
        Console.WriteLine("   ORDER BY Title");
        Console.WriteLine($"   -- Solo 1 consulta a la BD!\n");
        
        Console.WriteLine("✅ BENEFICIO:");
        Console.WriteLine("   • Query construida dinámicamente según condiciones");
        Console.WriteLine("   • Todos los filtros se aplican en SQL (eficiente)");
        Console.WriteLine("   • Solo 1 consulta a la BD al final");
        Console.WriteLine("   • No traes datos innecesarios a memoria");
        Console.WriteLine("========================================\n");
        
        Assert.NotNull(results);
    }
    
    #endregion
    
    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
