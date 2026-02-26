#  Guía de Aprendizaje Paso a Paso

Esta guía te llevará a través de cada concepto del proyecto, mostrándote exactamente qué debuguear, qué observar y cómo experimentar.

##  Índice de Aprendizaje

1. [LINQ: Deferred vs Immediate Execution](#1-linq-deferred-vs-immediate-execution) ⭐ **NUEVO**
2. [Client-Side vs Server-Side Evaluation](#2-client-side-vs-server-side-evaluation)
3. [Fluent API Configuration](#3-fluent-api-configuration)
4. [Sync vs Async Methods](#4-sync-vs-async-methods)
5. [Parallel Execution](#5-parallel-execution)
6. [Migrations Internals](#6-migrations-internals)
7. [Ejercicios Prácticos](#7-ejercicios-prácticos)

---

## 1. LINQ: Deferred vs Immediate Execution

###  Objetivo
Entender CUÁNDO se ejecuta una query LINQ en la base de datos.

###  Concepto Fundamental

**DEFERRED (Diferida)**: La query NO se ejecuta hasta que la iteras
**IMMEDIATE (Inmediata)**: La query se ejecuta INMEDIATAMENTE

###  Archivo
`Tests/ClientVsServerEvaluationTests.cs` - Sección: DEMO: Deferred vs Immediate Execution

###  ¿Qué es Deferred Execution?

```csharp
// PASO 1: Definir la query
var query = _context.Books.Where(b => b.Price > 15.00m);

// ❌ La base de datos NO se consultó todavía!
// ✅ 'query' es solo una EXPRESIÓN, no son datos

// PASO 2: Puedes seguir modificando
query = query.OrderBy(b => b.Title);
query = query.Take(5);

// ❌ Todavía NO se ejecutó!

// PASO 3: AHORA SÍ se ejecuta
var results = query.ToList();  // 💥 AQUÍ se consulta la BD
```

**Beneficios:**
- Puedes construir queries dinámicas paso a paso
- Solo 1 consulta a la BD (eficiente)
- Todos los filtros se combinan en una sola query SQL

###  ¿Qué es Immediate Execution?

Métodos que ejecutan INMEDIATAMENTE:
```csharp
.ToList()           // Devuelve List<T>
.ToArray()          // Devuelve T[]
.First()            // Devuelve primer elemento
.FirstOrDefault()   // Devuelve primer elemento o null
.Single()           // Devuelve único elemento
.Count()            // Devuelve int (cantidad)
.Any()              // Devuelve bool (existe?)
.Sum()              // Suma valores
.Average()          // Promedio
.Min() / .Max()     // Mínimo/Máximo
```

Todos estos ejecutan la query INMEDIATAMENTE:

```csharp
var count = _context.Books.Where(...).Count();
// 💥 Se ejecutó AQUÍ, devuelve un número

var book = _context.Books.Where(...).First();
// 💥 Se ejecutó AQUÍ, devuelve un Book

var books = _context.Books.Where(...).ToList();
// 💥 Se ejecutó AQUÍ, devuelve List<Book>
```

###  ⚠️ Peligro: Multiple Enumeration

```csharp
// ❌ MAL - La query se ejecuta 3 veces!
var query = _context.Books.Where(b => b.Price > 15.00m);

var count1 = query.Count();    // 💥 BD consultada (1ra vez)
var count2 = query.Count();    // 💥 BD consultada (2da vez)
var books = query.ToList();    // 💥 BD consultada (3ra vez)

// ✅ BIEN - Se ejecuta 1 sola vez
var books = _context.Books
    .Where(b => b.Price > 15.00m)
    .ToList();  // 💥 BD consultada UNA vez

var count1 = books.Count;      // ✅ En memoria
var count2 = books.Count;      // ✅ En memoria
var first = books.First();     // ✅ En memoria
```

**Regla:** Si vas a usar la query múltiples veces → usa `.ToList()` una vez

###  🔧 Uso Práctico: Queries Dinámicas

```csharp
// Construir query dinámicamente con Deferred Execution
var query = _context.Books.AsQueryable();

// Aplicar filtros según condiciones
if (!string.IsNullOrEmpty(searchTitle))
{
    query = query.Where(b => b.Title.Contains(searchTitle));
}

if (minPrice.HasValue)
{
    query = query.Where(b => b.Price > minPrice.Value);
}

if (orderByTitle)
{
    query = query.OrderBy(b => b.Title);
}

// Paginación
query = query.Skip((pageNumber - 1) * pageSize).Take(pageSize);

// AQUÍ se ejecuta TODO junto en 1 sola query SQL
var results = query.ToList();  // 💥 1 consulta eficiente a la BD
```

**SQL generado:**
```sql
SELECT TOP(5) * FROM Books
WHERE Title LIKE '%busqueda%'
AND Price > 10.00
ORDER BY Title
-- ¡Solo 1 consulta!
```

###  📊 ¿Cuándo usar cada una?

| Usa DEFERRED cuando... | Usa IMMEDIATE cuando... |
|------------------------|------------------------|
| Construyes queries dinámicas | Necesitas los datos AHORA |
| Aplicas filtros condicionales | Vas a iterar múltiples veces |
| Quieres optimizar antes de ejecutar | Ya no vas a modificar la query |
| Usas paginación (Skip/Take) | Necesitas contar/agregar datos |

###  🧪 Tests Demostrativos

Ejecuta estos tests para ver la diferencia:

```bash
dotnet test --filter "FullyQualifiedName~ClientVsServerEvaluationTests.Demo"
```

**Tests incluidos:**

1. **Demo_DeferredExecution_QueryNoSeEjecutaInmediatamente** 
   - Muestra cómo la query no se ejecuta hasta ToList()
   
2. **Demo_ImmediateExecution_SeEjecutaInmediatamente**
   - Demuestra todos los métodos que ejecutan inmediatamente
   
3. **Demo_ComparacionDeferredVsImmediate**
   - Comparación lado a lado con IQueryable vs List
   
4. **Demo_PeligroDeferredExecution_MultipleEnumeration**
   - El peligro de ejecutar la query múltiples veces
   
5. **Demo_QueryDinamica_BeneficioDeferredExecution**
   - Ejemplo real de query dinámica con filtros condicionales

**🔥 PON BREAKPOINTS y observa cuándo se ejecuta realmente la query!**

---

## 2. Client-Side vs Server-Side Evaluation

###  Objetivo
Entender cuándo EF Core ejecuta las queries en el servidor (SQL) vs en el cliente (memoria C#).

###  Archivo a Explorar
`Tests/ClientVsServerEvaluationTests.cs`

###  Paso 1: Observar una Query Server-Side

1. **Abre el archivo**: `ClientVsServerEvaluationTests.cs`

2. **Encuentra el test**: `ServerSideEvaluation_SimpleFilter_ExecutesOnDatabase` (línea 27)

```csharp
[Fact]
public void ServerSideEvaluation_SimpleFilter_ExecutesOnDatabase()
{
    // SERVER-SIDE: Este filtro se traduce a SQL
    var expensiveBooks = _context.Books
        .Where(b => b.Price > 15.00m)  //  PON UN BREAKPOINT AQUÍ
        .ToList();                      //  Y OTRO AQUÍ
        
    Assert.NotEmpty(expensiveBooks);
}
```

3. **Ejecuta el test en modo Debug**:
   - Click derecho en el test  "Debug Test"
   - O presiona F5 cuando estés en el test

4. **Observa la ventana de Output/Debug**:
   - Busca el log que dice algo como:
   ```
   Executed DbCommand (Xms) [Parameters=[], CommandType=Text...]
   SELECT [b].[BookId], [b].[Price], [b].[Title]...
   FROM [Books] AS [b]
   WHERE [b].[Price] > 15.00
   ```

5. **Lo que debes entender**:
   -  La condición `b.Price > 15.00m` se convirtió en `WHERE [b].[Price] > 15.00` en SQL
   -  La base de datos hizo el filtrado, no C#
   -  Solo los libros que cumplen la condición viajaron a la aplicación

###  Paso 2: Comparar con una Query Client-Side

1. **Encuentra el test**: `ClientSideEvaluation_ComputedProperty_ExecutesInMemory` (línea 38)

```csharp
[Fact]
public void ClientSideEvaluation_ComputedProperty_ExecutesInMemory()
{
    //  PON UN BREAKPOINT AQUÍ
    var authors = _context.Authors
        .AsEnumerable()  //  ESTO FUERZA CLIENT-SIDE
        .Where(a => a.FullName.Contains("García"))  //  Y AQUÍ
        .ToList();
        
    Assert.NotEmpty(authors);
}
```

2. **Ejecuta en modo Debug**

3. **Observa que NO hay un WHERE en el SQL**:
   ```
   SELECT [a].[AuthorId], [a].[FirstName], [a].[LastName]...
   FROM [Authors] AS [a]
   ```
   -  Se trajeron TODOS los autores
   -  El filtro `Contains("García")` se ejecutó en C#

###  Reglas Clave

| Operación | Server-Side | Client-Side |
|-----------|-------------|-------------|
| `Where(b => b.Price > 10)` |  SQL WHERE |  Se ejecuta en C# |
| `Where(b => b.FullName.Contains("X"))` |  FullName es computed |  Solo en C# |
| `Include(b => b.Author)` |  SQL JOIN | N/A |
| `Select(b => new { b.Title })` |  SQL SELECT específico |  Trae todo |
| `AsEnumerable()` |  Fuerza client-side |  Todo después es C# |

---

## 2. Fluent API Configuration

###  Objetivo
Entender cómo se configura el mapeo de datos y relaciones usando Fluent API.

###  Archivo Principal
`Data/LibraryContext.cs` - método `OnModelCreating`

###  Paso 1: Entender la Configuración de Propiedades

1. **Abre**: `Data/LibraryContext.cs` línea 53

```csharp
// ===== Book Configuration =====
modelBuilder.Entity<Book>(entity =>
{
    entity.HasKey(b => b.BookId);  //  Primary Key
    
    entity.Property(b => b.Title)
        .IsRequired()              //  NOT NULL
        .HasMaxLength(200);        //  VARCHAR(200)
        
    entity.Property(b => b.Price)
        .HasPrecision(18, 2);      //  DECIMAL(18,2)
```

###  Paso 2: Entender Relaciones One-to-Many

**Abre**: `Data/LibraryContext.cs` línea 77

```csharp
// One-to-many relationship: Book -> Author
entity.HasOne(b => b.Author)       //  Un libro tiene UN autor
    .WithMany(a => a.Books)        //  Un autor tiene MUCHOS libros
    .HasForeignKey(b => b.AuthorId)//  La FK es AuthorId
    .OnDelete(DeleteBehavior.Restrict); //  No puede borrar autor si tiene libros
```

###  Paso 3: Relaciones Many-to-Many

**Abre**: `Data/LibraryContext.cs` línea 119

```csharp
// ===== Many-to-Many Configuration: Book <-> Category =====
modelBuilder.Entity<Book>()
    .HasMany(b => b.Categories)    //  Un libro tiene MUCHAS categorías
    .WithMany(c => c.Books)        //  Una categoría tiene MUCHOS libros
    .UsingEntity<Dictionary<string, object>>(
        "BookCategory",            //  Tabla intermedia
```

---

## 3. Sync vs Async Methods

###  Objetivo
Entender la diferencia entre métodos síncronos y asíncronos, y cuándo usar cada uno.

###  Archivo
`Tests/SyncVsAsyncTests.cs`

###  Comparar Sync vs Async Básico

**Ver líneas 29 y 50**:

```csharp
// SYNC - Línea 29
[Fact]
public void Sync_GetAllBooks_ReturnsBooks()
{
    var books = _context.Books.ToList();  //  BREAKPOINT: bloquea thread
    Assert.NotEmpty(books);
}

// ASYNC - Línea 50
[Fact]
public async Task Async_GetAllBooks_ReturnsBooks()
{
    var books = await _context.Books.ToListAsync();  //  BREAKPOINT: libera thread
    Assert.NotEmpty(books);
}
```

###  ¿Qué significa "await"? (CONFUSIÓN MÁS COMÚN)

**PREGUNTA:** ¿await no bloquea el thread igual que sync?
**RESPUESTA:** NO! Es completamente diferente:

```
SYNC (ToList):
Thread ejecuta → BD responde (1 segundo) → Thread ESPERANDO  (bloqueado, no puede hacer nada)
                                           ↑
                                     DESPERDICIO DE RECURSOS

ASYNC (await ToListAsync):
Thread ejecuta → BD responde (1 segundo) → Thread LIBERADO (puede procesar otras peticiones)
                                           ↑
                                     EFICIENTE
```

###  Demostración Visual

```csharp
// SYNC - BLOQUEA el thread
public void SyncMethod()
{
    var books = _context.Books.ToList();  //  Thread bloqueado 1 segundo
    // Durante ese segundo, el thread NO PUEDE hacer nada más
}

// ASYNC - LIBERA el thread
public async Task AsyncMethod()
{
    var books = await _context.Books.ToListAsync();  //  Thread liberado mientras espera
    // Durante ese segundo, el thread puede:
    // - Procesar otras peticiones HTTP
    // - Ejecutar otros métodos async
    // - Manejar más usuarios simultáneamente
}
```

###  Ejemplo Real en una API Web

```csharp
// Con SYNC: 100 usuarios → necesitas 100 threads (muy costoso)
[HttpGet("sync")]
public IActionResult GetBooksSync()
{
    var books = _context.Books.ToList();  // Bloquea 1 thread por usuario
    return Ok(books);
}

// Con ASYNC: 100 usuarios → puede usar 10-20 threads (eficiente!)
[HttpGet("async")]
public async Task<IActionResult> GetBooksAsync()
{
    var books = await _context.Books.ToListAsync();  // Libera thread mientras espera BD
    return Ok(books);
}
```

###  Regla de Oro

```
 SYNC  = Bloquea thread = Solo para console apps simples o scripts
 ASYNC = Libera thread = SIEMPRE en APIs web/servicios/aplicaciones con múltiples usuarios

Respuesta corta: await NO bloquea, LIBERA el thread para que haga otras cosas
```

###  Tests de Demostración IMPRESCINDIBLES

**Ejecuta estos tests para ver la diferencia en acción:**

```bash
dotnet test --filter "FullyQualifiedName~Demo"
```

**1. Demo_AwaitNoBloquea_ThreadEsLiberado** (línea 220 aprox):
- Ejecuta 3 queries sync vs async
- Muestra los tiempos reales
- SYNC: 156ms (thread bloqueado)
- ASYNC: 9ms (thread liberado)

**2. Demo_APIWeb_SyncVsAsync_MultiUsuarios** (línea 280 aprox):
- Simula 5 usuarios en una API web
- SYNC: 5 usuarios = 5 threads bloqueados
- ASYNC: 5 usuarios = 2 threads (reutilizados)

**🔥 PON BREAKPOINTS en estos tests y observa cómo async NO bloquea!**

---

## 4. Parallel Execution

###  Objetivo
Entender cómo ejecutar múltiples queries en paralelo y procesar datos concurrentemente.

###  Archivo
`Tests/ParallelExecutionTests.cs`

###  Task.WhenAll (Lo Más Importante)

**Debuguea línea 27**:

```csharp
[Fact]
public async Task ParallelAsync_MultipleIndependentQueries_ExecuteConcurrently()
{
    var stopwatch = Stopwatch.StartNew();
    
    //  BREAKPOINT 1: Se lanzan las 4 tareas
    var booksTask = _context.Books.ToListAsync();
    var authorsTask = _context.Authors.ToListAsync();
    var categoriesTask = _context.Categories.ToListAsync();
    var reviewsTask = _context.Reviews.ToListAsync();
    
    // NO esperan una a la otra, corren en paralelo
    
    //  BREAKPOINT 2: Espera a que TODAS terminen
    await Task.WhenAll(booksTask, authorsTask, categoriesTask, reviewsTask);
    
    stopwatch.Stop();
    Console.WriteLine($"Paralelo: {stopwatch.ElapsedMilliseconds}ms");
}
```

###  Thread Safety - MUY IMPORTANTE ⚠️

**PREGUNTA:** ¿Por qué necesito crear un DbContext nuevo en cada thread?
**RESPUESTA:** Porque DbContext NO es thread-safe y puede corromper datos.

#### 🔴 ¿Qué pasa si NO creo una instancia nueva?

```csharp
//  INCORRECTO - Compartir DbContext entre threads
var tasks = Enumerable.Range(1, 10).Select(async i =>
{
    // ❌ Todos los threads usan el MISMO _context
    var books = await _context.Books.ToListAsync();
    return books;
});
```

**💥 PROBLEMAS que pueden ocurrir:**

1. **InvalidOperationException** - "A second operation started on this context"
2. **Datos corruptos** - El ChangeTracker mezcla cambios de diferentes threads
3. **Race conditions** - Múltiples threads modificando el mismo estado
4. **Deadlocks** - Threads esperando recursos bloqueados por otros threads
5. **Pérdida de cambios** - SaveChanges() guarda datos incorrectos

#### ✅ La forma CORRECTA

```csharp
//  CORRECTO - Cada thread tiene su PROPIO DbContext
var tasks = Enumerable.Range(1, 10).Select(async i =>
{
    // ✅ Nuevo contexto para cada thread
    using var context = new LibraryContext(options);
    var books = await context.Books.ToListAsync();
    return books;
});
```

**✅ BENEFICIOS:**

1. **Thread-safe** - Cada thread trabaja con su propia instancia
2. **ChangeTracker independiente** - No hay conflictos entre threads
3. **Conexión separada** - Cada contexto tiene su propia conexión
4. **Datos seguros** - No hay corrupción ni race conditions

#### 📊 Demostración Visual

```
❌ COMPARTIDO (1 DbContext):
Thread 1 ─┐
Thread 2 ─┼─→ [DbContext] ←─ ChangeTracker compartido ←─ 💥 CONFLICTOS
Thread 3 ─┘

✅ INDIVIDUAL (DbContext por thread):
Thread 1 ─→ [DbContext 1] ←─ ChangeTracker 1 ←─ ✅ Seguro
Thread 2 ─→ [DbContext 2] ←─ ChangeTracker 2 ←─ ✅ Seguro
Thread 3 ─→ [DbContext 3] ←─ ChangeTracker 3 ←─ ✅ Seguro
```

#### 🔍 Internals: Por qué NO es thread-safe

DbContext mantiene **estado mutable** interno:

1. **ChangeTracker** - Rastrea qué entidades están modificadas
   - NO diseñado para concurrencia
   - Puede perder cambios si múltiples threads lo modifican

2. **Connection** - Conexión a la base de datos
   - Una conexión no puede ejecutar múltiples comandos simultáneamente
   - Puede causar InvalidOperationException

3. **Cache de entidades** - Entidades ya cargadas en memoria
   - Compartir cache entre threads = datos inconsistentes
   - Puede devolver entidades en estado incorrecto

#### 🧪 Tests Demostrativos

Ejecuta estos tests para ver el problema en acción:

```bash
dotnet test --filter "FullyQualifiedName~ParallelExecutionTests.Demo"
```

**Tests incluidos:**

1. **Demo_CompartirDbContext_PELIGROSO** - Muestra por qué compartir es malo
2. **Demo_ContextPorThread_CORRECTO** - La forma correcta
3. **Demo_ChangeTracker_PorQueNoEsThreadSafe** - Explica los internals
4. **Demo_ComparacionRendimiento_SharedVsIndividual** - Compara ambos enfoques

**🔥 OBSERVA en la consola cómo el contexto compartido puede causar problemas!**

---

## 5. Migrations Internals

###  Objetivo
Entender cómo funcionan las migraciones internamente y cómo inspeccionar el modelo.

###  Archivo
`Tests/MigrationsInternalsTests.cs`

###  Inspeccionar el Modelo

**Debuguea línea 83**:

```csharp
[Fact]
public void Migration_ModelSnapshot_ReflectsCurrentModel()
{
    var model = _context.Model;  //  BREAKPOINT
    var entityTypes = model.GetEntityTypes().ToList();
    
    // En Watch agrega:
    // entityTypes.Select(e => e.Name)
    // Verás: Author, Book, Category, Review, Dictionary (BookCategory)
}
```

###  Seed Data

**Ve a**: `Data/LibraryContext.cs` línea 145

```csharp
private void SeedData(ModelBuilder modelBuilder)
{
    // Así se define seed data
    modelBuilder.Entity<Author>().HasData(
        new Author { 
            AuthorId = 1,  //  IMPORTANTE: especificar IDs
            FirstName = "Gabriel",
            LastName = "García Márquez",
            BirthDate = new DateTime(1927, 3, 6),
            Country = "Colombia"
        }
    );
}
```

---

## 6. Ejercicios Prácticos

###  Ejercicio 1: Tu Primera Query

Crea este test en `ClientVsServerEvaluationTests.cs`:

```csharp
[Fact]
public void MiEjercicio_BuscarLibrosPorTitulo()
{
    // SERVER-SIDE
    var serverBooks = _context.Books
        .Where(b => b.Title.Contains("amor"))
        .ToList();
    
    Console.WriteLine($"Server encontró: {serverBooks.Count}");
    
    // CLIENT-SIDE
    var clientBooks = _context.Books
        .AsEnumerable()
        .Where(b => b.Title.Split(" ").Length > 3)
        .ToList();
    
    Console.WriteLine($"Client encontró: {clientBooks.Count}");
}
```

###  Ejercicio 2: Include y Navegación

```csharp
[Fact]
public void MiEjercicio_CargarLibrosConAutor()
{
    var books = _context.Books
        .Include(b => b.Author)      //  BREAKPOINT
        .Include(b => b.Categories)
        .Include(b => b.Reviews)
        .ToList();
    
    //  BREAKPOINT: inspecciona books[0].Author
    foreach (var book in books)
    {
        Console.WriteLine($"{book.Title} by {book.Author.FullName}");
    }
}
```

###  Ejercicio 3: Async Paralelo

```csharp
[Fact]
public async Task MiEjercicio_CompararParalelo()
{
    // SECUENCIAL
    var sw1 = Stopwatch.StartNew();
    var books1 = await _context.Books.ToListAsync();
    var authors1 = await _context.Authors.ToListAsync();
    sw1.Stop();
    
    // PARALELO
    var sw2 = Stopwatch.StartNew();
    var t1 = _context.Books.ToListAsync();
    var t2 = _context.Authors.ToListAsync();
    await Task.WhenAll(t1, t2);
    sw2.Stop();
    
    Console.WriteLine($"Secuencial: {sw1.ElapsedMilliseconds}ms");
    Console.WriteLine($"Paralelo: {sw2.ElapsedMilliseconds}ms");
}
```

---

##  Checklist de Aprendizaje

Marca cada concepto debugueando:

### Client vs Server Evaluation
- [ ] Entiendo qué se traduce a SQL y qué no
- [ ] Sé usar `AsEnumerable()` para forzar client-side
- [ ] Entiendo `Include()` para eager loading

### Fluent API
- [ ] Sé configurar propiedades (Required, MaxLength)
- [ ] Entiendo relaciones One-to-Many
- [ ] Entiendo relaciones Many-to-Many
- [ ] Entiendo DeleteBehavior

### Sync vs Async
- [ ] Entiendo diferencia entre `ToList()` y `ToListAsync()`
- [ ] Sé cuándo usar async (APIs) vs sync (console)

### Parallel Execution
- [ ] Sé usar `Task.WhenAll()` para queries paralelas
- [ ] Entiendo que DbContext NO es thread-safe
- [ ] Puedo usar `Parallel.ForEach()` para procesamiento

### Migrations
- [ ] Entiendo cómo inspeccionar el modelo
- [ ] Entiendo cómo funciona seed data

---

##  Tips Finales de Debugging

### Ver SQL Generado
Ya está configurado, mira la ventana Output durante los tests.

### Inspeccionar ChangeTracker
```csharp
var entries = _context.ChangeTracker.Entries();
// En Debug Watch: 
// entries.Select(e => new { e.Entity.GetType().Name, e.State })
```

### Ver Query sin Ejecutarla
```csharp
var query = _context.Books.Where(b => b.Price > 15);
var sql = query.ToQueryString();
Console.WriteLine(sql);
```

---

##  Ruta de Aprendizaje Recomendada

### Día 1: Client vs Server
1. Ejecuta `dotnet test --filter "FullyQualifiedName~ClientVsServerEvaluationTests"`
2. Debuguea cada test con breakpoints
3. Observa los logs de SQL
4. Haz el Ejercicio 1

### Día 2: Fluent API
1. Lee `LibraryContext.cs` completo
2. Debuguea `MigrationsInternalsTests`
3. Agrega tu propia entidad (Ejercicio 4)

### Día 3: Async
1. Ejecuta `SyncVsAsyncTests`
2. Compara tiempos
3. Haz el Ejercicio 3

### Día 4: Parallel
1. Ejecuta `ParallelExecutionTests`
2. Experimenta con `Task.WhenAll`
3. Entiende thread-safety

### Día 5: Integración
1. Migra a SQL Server (ver `SQL_SERVER_MIGRATION.md`)
2. Ejecuta TODOS los tests
3. Crea tus propios escenarios

---

**¡Empieza debugueando el primer test de Client vs Server!** 

Cada breakpoint es una oportunidad de aprender algo nuevo.
