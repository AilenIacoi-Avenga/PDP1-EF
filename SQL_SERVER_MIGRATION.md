# Guía de Migración a SQL Server

Este documento explica cómo migrar el proyecto de InMemory Database a SQL Server para aprovechar todas las características de Entity Framework Core.

## 📋 Pasos para Migrar a SQL Server

### 1. Actualizar Connection String

Crear un archivo `appsettings.json` en la raíz del proyecto:

```json
{
  "ConnectionStrings": {
    "LibraryDatabase": "Server=(localdb)\\mssqllocaldb;Database=LibraryTestDb;Trusted_Connection=True;MultipleActiveResultSets=true"
  }
}
```

Para Azure SQL Database:
```json
{
  "ConnectionStrings": {
    "LibraryDatabase": "Server=tcp:your-server.database.windows.net,1433;Database=LibraryTestDb;User ID=your-username;Password=your-password;Encrypt=True;TrustServerCertificate=False;"
  }
}
```

### 2. Agregar Paquete de Configuration (Opcional)

```bash
dotnet add package Microsoft.Extensions.Configuration.Json
```

### 3. Crear Contexto para SQL Server

Modificar `LibraryContext.cs` para soportar ambos providers:

```csharp
public class LibraryContext : DbContext
{
    public DbSet<Author> Authors { get; set; }
    public DbSet<Book> Books { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<Review> Reviews { get; set; }
    
    // Constructor para tests con InMemory
    public LibraryContext(DbContextOptions<LibraryContext> options) : base(options)
    {
    }
    
    // Constructor para uso con SQL Server desde código
    public LibraryContext(string connectionString)
        : base(new DbContextOptionsBuilder<LibraryContext>()
            .UseSqlServer(connectionString)
            .Options)
    {
    }
    
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            // Fallback a SQL Server si no se configuró
            optionsBuilder.UseSqlServer(
                "Server=(localdb)\\mssqllocaldb;Database=LibraryTestDb;Trusted_Connection=True;");
        }
    }
    
    // ... resto del código OnModelCreating ...
}
```

### 4. Crear Migraciones

```bash
# Agregar migración inicial
dotnet ef migrations add InitialCreate

# Ver el código generado en Migrations/YYYYMMDDHHMMSS_InitialCreate.cs
# Revisar Up() y Down() methods

# Aplicar migración
dotnet ef database update
```

### 5. Actualizar Tests para SQL Server

Crear una clase base para tests de SQL Server:

```csharp
public abstract class SqlServerTestBase : IDisposable
{
    protected readonly LibraryContext _context;
    private readonly string _databaseName;
    
    protected SqlServerTestBase()
    {
        _databaseName = $"LibraryTest_{Guid.NewGuid()}";
        
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseSqlServer($"Server=(localdb)\\mssqllocaldb;Database={_databaseName};Trusted_Connection=True;")
            .EnableSensitiveDataLogging()
            .LogTo(Console.WriteLine, LogLevel.Information)
            .Options;
            
        _context = new LibraryContext(options);
        _context.Database.EnsureCreated();
    }
    
    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
```

Ejemplo de test actualizado:

```csharp
public class SqlServerTransactionTests : SqlServerTestBase
{
    [Fact]
    public async Task Transaction_Commit_SavesData()
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        
        try
        {
            var newBook = new Book
            {
                Title = "Test Book",
                ISBN = "978-0000000099",
                AuthorId = 1,
                PublishedDate = DateTime.Now,
                Price = 29.99m,
                PageCount = 300
            };
            
            await _context.Books.AddAsync(newBook);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            
            // Verify in new context
            using var verifyContext = new LibraryContext(_context.Database.GetConnectionString()!);
            var savedBook = await verifyContext.Books
                .FirstOrDefaultAsync(b => b.ISBN == "978-0000000099");
            
            Assert.NotNull(savedBook);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
```

### 6. Comandos de Migraciones Útiles

```bash
# Listar todas las migraciones
dotnet ef migrations list

# Crear script SQL de todas las migraciones
dotnet ef migrations script -o migration.sql

# Crear script SQL desde una migración específica
dotnet ef migrations script PreviousMigration TargetMigration

# Revertir a migración anterior
dotnet ef database update PreviousMigrationName

# Ver información de la última migración
dotnet ef migrations list --no-build

# Eliminar última migración (si no se aplicó)
dotnet ef migrations remove

# Ver el SQL que se generaría sin aplicarlo
dotnet ef migrations script --idempotent -o migration.sql
```

## 🔧 Configuración Avanzada

### Configurar Timeouts y Retry Logic

```csharp
optionsBuilder.UseSqlServer(
    connectionString,
    sqlServerOptions =>
    {
        sqlServerOptions.CommandTimeout(60);
        sqlServerOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorNumbersToAdd: null);
    });
```

### Configurar Logging Detallado

```csharp
optionsBuilder
    .UseSqlServer(connectionString)
    .EnableSensitiveDataLogging()
    .EnableDetailedErrors()
    .LogTo(Console.WriteLine, new[] {
        DbLoggerCategory.Database.Command.Name,
        DbLoggerCategory.Database.Transaction.Name
    }, LogLevel.Information);
```

### Configurar Pooling de Conexiones

En el connection string:
```
Server=...;Database=...;Min Pool Size=5;Max Pool Size=100;Pooling=true;
```

## 📊 Ventajas de SQL Server sobre InMemory

### 1. Transacciones Reales
```csharp
// Isolation levels
await using var transaction = await _context.Database.BeginTransactionAsync(
    IsolationLevel.ReadCommitted);

// Savepoints
await transaction.CreateSavepointAsync("SavePoint1");
await transaction.RollbackToSavepointAsync("SavePoint1");
```

### 2. SQL Real Generado
```csharp
var query = _context.Books.Where(b => b.Price > 15);
var sql = query.ToQueryString(); // Ver el SQL exacto
Console.WriteLine(sql);
```

### 3. Índices y Performance
```csharp
// Los índices realmente mejoran el performance
var stopwatch = Stopwatch.StartNew();
var books = await _context.Books
    .Where(b => b.ISBN == "978-0307474728")
    .ToListAsync();
stopwatch.Stop();
Console.WriteLine($"Query time: {stopwatch.ElapsedMilliseconds}ms");
```

### 4. Constraints y Validaciones
```csharp
// Check constraints funcionan
// Triggers
// Computed columns
modelBuilder.Entity<Book>()
    .Property(b => b.PriceWithTax)
    .HasComputedColumnSql("[Price] * 1.21"); // IVA Argentina
```

### 5. Stored Procedures y Raw SQL
```csharp
// Ejecutar stored procedure
var books = await _context.Books
    .FromSqlRaw("EXEC GetBooksByAuthor @AuthorId", authorId)
    .ToListAsync();

// Raw SQL con parámetros
await _context.Database.ExecuteSqlRawAsync(
    "UPDATE Books SET Price = Price * {0} WHERE AuthorId = {1}",
    1.1m, 1);
```

## 🎯 Ejemplo Completo: Test con SQL Server

```csharp
public class CompleteSqlServerExample
{
    [Fact]
    public async Task CompleteWorkflow_WithSqlServer()
    {
        var connectionString = "Server=(localdb)\\mssqllocaldb;Database=LibraryTest;Trusted_Connection=True;";
        
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseSqlServer(connectionString)
            .Options;
        
        using var context = new LibraryContext(options);
        
        // 1. Asegurar que la BD existe y aplicar migraciones
        await context.Database.MigrateAsync();
        
        // 2. Iniciar transacción
        await using var transaction = await context.Database.BeginTransactionAsync();
        
        try
        {
            // 3. Crear datos
            var author = new Author
            {
                FirstName = "Julio",
                LastName = "Cortázar",
                BirthDate = new DateTime(1914, 8, 26),
                Country = "Argentina"
            };
            
            context.Authors.Add(author);
            await context.SaveChangesAsync();
            
            var book = new Book
            {
                Title = "Rayuela",
                ISBN = "978-8420471839",
                AuthorId = author.AuthorId,
                PublishedDate = new DateTime(1963, 1, 1),
                Price = 24.99m,
                PageCount = 736
            };
            
            context.Books.Add(book);
            await context.SaveChangesAsync();
            
            // 4. Crear savepoint
            await transaction.CreateSavepointAsync("AfterBookCreation");
            
            // 5. Agregar review
            var review = new Review
            {
                BookId = book.BookId,
                ReviewerName = "Literary Critic",
                Rating = 5,
                Comment = "A masterpiece of Latin American literature",
                ReviewDate = DateTime.Now
            };
            
            context.Reviews.Add(review);
            await context.SaveChangesAsync();
            
            // 6. Commit transaction
            await transaction.CommitAsync();
            
            // 7. Verificar con query separada
            var savedBook = await context.Books
                .Include(b => b.Author)
                .Include(b => b.Reviews)
                .FirstOrDefaultAsync(b => b.ISBN == "978-8420471839");
            
            Assert.NotNull(savedBook);
            Assert.Equal("Cortázar", savedBook.Author.LastName);
            Assert.Single(savedBook.Reviews);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
        finally
        {
            // Limpiar
            await context.Database.EnsureDeletedAsync();
        }
    }
}
```

## 🔍 Debugging y Troubleshooting

### Ver Queries Generadas

```csharp
// En Development
optionsBuilder
    .UseSqlServer(connectionString)
    .LogTo(Console.WriteLine, LogLevel.Information)
    .EnableSensitiveDataLogging();
```

### SQL Server Profiler

1. Abrir SQL Server Profiler
2. Conectar a (localdb)\mssqllocaldb
3. Ver queries en tiempo real

### Inspeccionar Migraciones

```bash
# Ver migración sin aplicarla
dotnet ef migrations script --output migration.sql

# Ver diferencias entre modelo y BD
dotnet ef dbcontext optimize
```

## 📚 Recursos Adicionales

- [EF Core SQL Server Provider](https://docs.microsoft.com/ef/core/providers/sql-server/)
- [EF Core Migrations](https://docs.microsoft.com/ef/core/managing-schemas/migrations/)
- [Connection Resilience](https://docs.microsoft.com/ef/core/miscellaneous/connection-resiliency)
- [SQL Server LocalDB](https://docs.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb)

## ✅ Checklist de Migración

- [ ] Agregar connection string
- [ ] Crear migración inicial
- [ ] Aplicar migración a BD de desarrollo
- [ ] Actualizar tests para usar SQL Server (opcional)
- [ ] Configurar retry logic
- [ ] Configurar logging
- [ ] Documentar proceso de deployment
- [ ] Crear scripts de migración para producción
- [ ] Testear rollback de migraciones
- [ ] Configurar backup strategy

---

**Nota:** Para ambientes de producción, considera usar Azure SQL Database o SQL Server en un servidor dedicado con configuraciones de alta disponibilidad y disaster recovery.
