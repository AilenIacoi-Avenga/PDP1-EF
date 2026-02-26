# EF Core Test Project

Proyecto de pruebas en .NET con xUnit que demuestra conceptos avanzados de Entity Framework Core.

## 📋 Descripción

Este proyecto es un ejemplo educativo completo que ilustra:
- **Relaciones entre entidades** (One-to-Many, Many-to-Many)
- **DbContext con Fluent API** para configuración de mapeo de datos
- **Client-Side vs Server-Side Evaluation** en LINQ
- **Métodos Síncronos vs Asíncronos**
- **Ejecución Paralela** con Entity Framework Core
- **Internals de Migraciones**

## 🏗️ Estructura del Proyecto

```
EFCoreTestProject/
├── Models/                          # Modelos de entidades
│   ├── Author.cs                    # Autor (One-to-Many con Books)
│   ├── Book.cs                      # Libro (Many-to-One con Author, Many-to-Many con Categories)
│   ├── Category.cs                  # Categoría (Many-to-Many con Books)
│   └── Review.cs                    # Reseña (Many-to-One con Book)
├── Data/
│   └── LibraryContext.cs           # DbContext con Fluent API
└── Tests/
    ├── ClientVsServerEvaluationTests.cs    # Tests de evaluación LINQ
    ├── SyncVsAsyncTests.cs                 # Tests síncronos vs asíncronos
    ├── ParallelExecutionTests.cs           # Tests de ejecución paralela
    └── MigrationsInternalsTests.cs         # Tests de migraciones
```

## 🔗 Relaciones entre Entidades

### One-to-Many (Uno a Muchos)
- **Author → Books**: Un autor puede tener múltiples libros
- **Book → Reviews**: Un libro puede tener múltiples reseñas

### Many-to-Many (Muchos a Muchos)
- **Book ↔ Category**: Un libro puede tener múltiples categorías y una categoría puede tener múltiples libros

## 🎯 Conceptos Demostrados

### 1. Client-Side vs Server-Side Evaluation

**Server-Side (Evaluación en el Servidor):**
```csharp
// Se traduce a SQL y ejecuta en la base de datos
var expensiveBooks = _context.Books
    .Where(b => b.Price > 15.00m)
    .ToList();
```

**Client-Side (Evaluación en el Cliente):**
```csharp
// Se ejecuta en memoria después de traer los datos
var authors = _context.Authors
    .AsEnumerable()
    .Where(a => a.FullName.Contains("García"))
    .ToList();
```

**Tests incluidos:**
- ✅ Filtros simples (Server-Side)
- ✅ Propiedades computadas (Client-Side)
- ✅ Navegación con Include (Server-Side)
- ✅ Métodos personalizados (Client-Side)
- ✅ Agregaciones (Server-Side)
- ✅ Evaluación mixta
- ✅ Joins complejos con múltiples Includes
- ✅ GroupBy (Server-Side)
- ✅ Manipulación compleja de strings (Client-Side)

### 2. Fluent API Configuration

Configuración avanzada de mapeo de datos:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    // Configuración de propiedades
    modelBuilder.Entity<Book>(entity =>
    {
        entity.Property(b => b.Title)
            .IsRequired()
            .HasMaxLength(200);
            
        entity.Property(b => b.Price)
            .HasPrecision(18, 2);
            
        // Índice único
        entity.HasIndex(b => b.ISBN)
            .IsUnique();
            
        // Relación One-to-Many
        entity.HasOne(b => b.Author)
            .WithMany(a => a.Books)
            .HasForeignKey(b => b.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
    });
    
    // Relación Many-to-Many
    modelBuilder.Entity<Book>()
        .HasMany(b => b.Categories)
        .WithMany(c => c.Books)
        .UsingEntity<Dictionary<string, object>>(
            "BookCategory",
            j => j.HasOne<Category>().WithMany().HasForeignKey("CategoryId"),
            j => j.HasOne<Book>().WithMany().HasForeignKey("BookId")
        );
}
```

**Características demostradas:**
- ✅ Restricciones de longitud y requeridos
- ✅ Precisión decimal
- ✅ Índices simples y compuestos
- ✅ Índices únicos
- ✅ Relaciones con configuración de Delete Behavior
- ✅ Check Constraints
- ✅ Seed Data
- ✅ Propiedades ignoradas

### 3. Sync vs Async Methods

**Métodos Síncronos:**
```csharp
// Bloquea el thread hasta completar
var books = _context.Books.ToList();
_context.SaveChanges();
```

**Métodos Asíncronos:**
```csharp
// Libera el thread mientras espera
var books = await _context.Books.ToListAsync();
await _context.SaveChangesAsync();
```

**Tests incluidos:**
- ✅ CRUD operations (Create, Read, Update, Delete)
- ✅ Queries complejas con Include
- ✅ Transacciones
- ✅ Count, Any, FirstOrDefault, SingleOrDefault
- ✅ Streaming con AsAsyncEnumerable
- ✅ Comparación de performance

### 4. Parallel Execution

**Task.WhenAll (Múltiples queries en paralelo):**
```csharp
var booksTask = _context.Books.ToListAsync();
var authorsTask = _context.Authors.ToListAsync();
var categoriesTask = _context.Categories.ToListAsync();

await Task.WhenAll(booksTask, authorsTask, categoriesTask);
```

**Parallel.ForEach (Procesamiento CPU-bound):**
```csharp
Parallel.ForEach(books, book =>
{
    // Procesamiento intensivo de CPU
});
```

**PLINQ (Parallel LINQ):**
```csharp
var results = books
    .AsParallel()
    .Where(b => b.Price > 15.00m)
    .Select(b => new { b.Title, b.Price })
    .ToList();
```

**Tests incluidos:**
- ✅ Task.WhenAll para queries independientes
- ✅ Múltiples instancias de DbContext (thread-safety)
- ✅ Parallel.ForEach con MaxDegreeOfParallelism
- ✅ PLINQ con AsParallel()
- ✅ PLINQ ordenado con AsOrdered()
- ✅ Concurrent Collections (ConcurrentBag, ConcurrentDictionary)
- ✅ Task.WhenAny para primera tarea completada
- ✅ CancellationToken para cancelar operaciones
- ✅ Producer-Consumer pattern con Channels
- ✅ Comparación de performance Sequential vs Parallel

### 5. Migrations Internals

**Conceptos de Migraciones:**

```bash
# Crear migración inicial
dotnet ef migrations add InitialCreate

# Aplicar migraciones
dotnet ef database update

# Ver migraciones pendientes
dotnet ef migrations list

# Revertir a una migración específica
dotnet ef database update PreviousMigrationName

# Eliminar última migración
dotnet ef migrations remove
```

**Tests incluidos:**
- ✅ EnsureCreated / EnsureDeleted
- ✅ Inspección de migraciones pendientes y aplicadas
- ✅ Análisis del modelo (Model Snapshot)
- ✅ Configuración de entidades
- ✅ Inspección de relaciones y foreign keys
- ✅ Análisis de índices y constraints
- ✅ Verificación de seed data
- ✅ Explicación de conceptos y escenarios comunes

## 🚀 Cómo Ejecutar

### Prerrequisitos
- .NET 9.0 SDK o superior
- Visual Studio 2022 / VS Code / Rider

### Pasos

1. **Clonar o abrir el proyecto:**
```bash
cd c:\Users\AilenIacoi\source\repos\PDP\EFCoreTestProject
```

2. **Restaurar paquetes:**
```bash
dotnet restore
```

3. **Ejecutar todos los tests:**
```bash
dotnet test
```

4. **Ejecutar tests específicos:**
```bash
# Tests de Client vs Server Evaluation
dotnet test --filter "FullyQualifiedName~ClientVsServerEvaluationTests"

# Tests de Sync vs Async
dotnet test --filter "FullyQualifiedName~SyncVsAsyncTests"

# Tests de Parallel Execution
dotnet test --filter "FullyQualifiedName~ParallelExecutionTests"

# Tests de Migrations
dotnet test --filter "FullyQualifiedName~MigrationsInternalsTests"
```

5. **Ejecutar con logging detallado:**
```bash
dotnet test --logger "console;verbosity=detailed"
```

## 📊 Datos de Prueba (Seed Data)

El proyecto incluye datos de semilla con autores y libros latinoamericanos:

### Autores:
- Gabriel García Márquez (Colombia)
- Jorge Luis Borges (Argentina)
- Isabel Allende (Chile)

### Libros:
- Cien años de soledad
- El amor en los tiempos del cólera
- Ficciones
- El Aleph
- La casa de los espíritus

### Categorías:
- Fiction
- Magic Realism
- Short Stories
- Historical Fiction

## 🔑 Conceptos Clave Aprendidos

### DbContext
- **Thread-Safety**: DbContext NO es thread-safe. Usar una instancia por thread/operación paralela
- **Lifetime**: Usar instancias de corta duración (scope o request)
- **Tracking**: Change Tracker monitorea cambios en entidades

### LINQ y Entity Framework
- **Deferred Execution**: Las queries no se ejecutan hasta ToList(), FirstOrDefault(), etc.
- **Expression Trees**: LINQ se traduce a SQL cuando es posible
- **Client Evaluation**: Operaciones no traducibles se ejecutan en memoria

### Async/Await
- **Scalability**: Async libera threads para manejar más requests
- **I/O Bound**: Ideal para operaciones de base de datos
- **CPU Bound**: Usar Parallel.ForEach o PLINQ

### Parallel Programming
- **Data Parallelism**: Procesar colecciones en paralelo
- **Task Parallelism**: Ejecutar múltiples operaciones simultáneamente
- **Thread-Safety**: Usar Concurrent Collections cuando sea necesario

## 📚 Paquetes NuGet Utilizados

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore" Version="9.0.0" />
<PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="9.0.0" />
<PackageReference Include="Microsoft.EntityFrameworkCore.InMemory" Version="9.0.0" />
<PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="9.0.0" />
<PackageReference Include="xunit" Version="..." />
```

## 🎓 Recursos de Aprendizaje

- [Entity Framework Core Documentation](https://docs.microsoft.com/ef/core/)
- [xUnit Documentation](https://xunit.net/)
- [Async/Await Best Practices](https://docs.microsoft.com/dotnet/csharp/async)
- [Parallel Programming in .NET](https://docs.microsoft.com/dotnet/standard/parallel-programming/)

## 📝 Notas Importantes

1. **InMemory Database**: Este proyecto usa InMemory database para tests. Para producción, cambiar a SQL Server u otro provider.

2. **Migrations**: Las migraciones no se aplican completamente con InMemory. Para ver el flujo completo de migraciones, usar SQL Server.

3. **Performance**: Los tiempos de ejecución en InMemory son muy rápidos. En bases de datos reales con latencia de red, las diferencias entre sync/async y parallel/sequential son más pronunciadas.

4. **Thread-Safety**: Siempre crear una nueva instancia de DbContext para operaciones paralelas.

## 🏆 Tests Summary

Total de tests implementados: **50+**

- Client vs Server Evaluation: 10 tests
- Sync vs Async: 20 tests
- Parallel Execution: 15 tests
- Migrations Internals: 20 tests

## 🤝 Contribuciones

Este es un proyecto educativo. Puedes extenderlo agregando:
- Más entidades y relaciones
- Tests de performance benchmarking
- Implementación con SQL Server real
- Ejemplos de Query Splitting
- Ejemplos de Global Query Filters
- Implementación de Soft Delete
- Ejemplos de Owned Entities

## 📄 Licencia

Este proyecto es de código abierto y está disponible para propósitos educativos.

---

**Creado con fines educativos para demostrar conceptos avanzados de Entity Framework Core** 🚀
