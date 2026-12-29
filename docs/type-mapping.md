# Type mapping

This page says how a .NET value becomes a CEL value and how a CEL value becomes a .NET value. The input rows apply wherever a value enters an expression: the bindings of `CelBindings`, the declaration `AddVariable<T>`, and the arguments and the results of the functions of the application. The result rows apply to the result of `Compile<T>`, `Evaluate<T>` and the one-step call, and to the parameters of the typed delegates of the functions of the application.

The rows of `decimal`, which exist on both targets (`Decimal128` on .NET 11 only), are in the section [Decimal](#decimal). The classes, structures and interfaces of the application that a type context describes have their rows in the sections [Types of a type context](#types-of-a-type-context), [Names of fields](#names-of-fields) and [Presence and null](#presence-and-null). The messages of protobuf have their rows in the section [Protobuf messages](#protobuf-messages), and the values of `optional` in the section [Optional values](#optional-values). The objects of the application, the collections of the application and `JsonElement` have their rows below, and the types described at run time are on the page [Types described at run time](runtime-types.md). A .NET type outside the rows is the build error `TypeNotDeclared` (4008) for a variable or a function, and an `ArgumentException` for the type `T` of a result.

An error of a conversion is an error of the result, not an exception, except the conditions that the documentation of a method names. A refusal of a value to enter the expression is an error value where the value is read: the binding when the expression reads the variable, the result of a function at the call.

## Input: a .NET type to a CEL type

`AddVariable<T>(name)` takes the CEL type from `T` by these rows; `AddVariable(name, type)` gives it explicitly. A value of another type than the declared one is the evaluation error `BindingTypeMismatch` (3011) with the name of the variable. The type is checked at any depth: the elements of a list and the keys and the values of a map are checked against the parameters of the declared type, except `dyn` and the type parameters. A variable without a value is the error `Unbound` (3009) when the expression reads it. An exception of application code during a read is the error `ApplicationException` (3014) with the original exception.

| .NET type | CEL type | How it is read |
| :- | :- | :- |
| `long`, `int`, `short`, `sbyte`, `nint` | `int` | exactly |
| `ulong`, `uint`, `ushort`, `byte`, `nuint` | `uint` | exactly |
| `double`, `float`, `Half` | `double` | exactly, a `float` and a `Half` are widened |
| `bool` | `bool` | as it is |
| `string` | `string` | the same instance, without a copy; a `null` reference is the value `null` |
| `Guid` | `string` | the format `D`, in lower case |
| `char` | `string` | a string of one UTF-16 unit, made when the value is read. A lone surrogate (U+D800 to U+DFFF) is no CEL string: the evaluation error `InvalidArgument` (3008) that names the type and the member, and an `ArgumentException` of `CelBindings.Add` |
| `Int128`, `BigInteger` | `int` | exactly when the value is in the range of `long`, otherwise the evaluation error `ConversionRange` (3007) that names the type and the member, and an `ArgumentException` of `CelBindings.Add`; never a truncated number. The CEL type follows the .NET type, so a `BigInteger` above `long.MaxValue` is out of range even where it would fit a `uint` |
| `UInt128` | `uint` | exactly up to `ulong.MaxValue`, otherwise as above |
| `DateOnly` | `date` | exactly, from 0001-01-01 to 9999-12-31. The type `date` is declared by the [`calendar` extension](extensions.md#set-calendar-version-1): without the set, selecting such a member is `FieldNotAccessible` (2007) that names the set, and a variable of the type is `TypeNotDeclared` (4008). A `DateOnly?` has the type `date` too, since CEL has no wrapper of it: a member without a value is `UnexpectedNull` and `has()` is false |
| `TimeOnly` | `time_of_day` | exactly, with a precision of 100 nanoseconds, the precision of `TimeOnly`; as `DateOnly` in every other respect |
| an enumeration, also `[Flags]` | `int` | the underlying value. The value of an enumeration on `ulong` above the range of `int` is the evaluation error `ConversionRange` (3007) |
| `byte[]`, `ReadOnlyMemory<byte>` | `bytes` | without a copy; a `null` array is the value `null`. The application does not change the buffer while an evaluation reads it |
| `CelTimestamp` | `timestamp` | as it is, to the nanosecond |
| `DateTimeOffset` | `timestamp` | the same moment in UTC; the offset is not kept |
| `DateTime` of the kind `Utc` | `timestamp` | the same moment; another kind is refused, see [Time](#time) |
| `CelDuration` | `duration` | as it is |
| `TimeSpan` | `duration` | exactly, a tick is 100 ns; a value outside the range of `duration` is `ConversionRange` |
| `System.Decimal`; `Decimal128` on .NET 11 | `decimal`; needs the extension set `decimal`, see [Decimal](#decimal) | exactly: the digits, the exponent and the sign of a zero are kept; a NaN and an infinity are no values |
| `Nullable<X>`, `X` a value type of the rows above | the wrapper of the CEL type of `X`, such as `wrapper(int)`; for time and for decimal the type of `X` itself, since CEL has no wrapper of them | `null` is the value `null`; for time and for decimal it fits no type, see [Time](#time) and [Decimal](#decimal) |
| `CelValue` | `dyn` | as it is |
| `CelOptional<X>`, `X` a type of these rows | `optional_type(E)`, with `E` the CEL type of `X`; needs the set `optional`, see [Optional values](#optional-values) | the empty structure is `optional.none()`, a structure that has a value is `optional.of` of the converted value, a `null` among them |
| `CelList`, `CelMap` | `list(dyn)`, `map(dyn, dyn)` | as they are; a `null` reference is the value `null` |
| `JsonElement` | `dyn` | by its kind, lazily; see [`JsonElement`](#jsonelement) |
| `object` | `dyn` | by the row of its runtime type; a boxed `CelValue`, `CelList` or `CelMap` as it is; a `JsonElement` by its section; any other instance as a bare object value, which the expression reads by the rules of [Objects and collections](#objects-and-collections); `null` is the value `null` |

A `null` reference of a reference type of these rows is the value `null`, whatever the static type. The value `null` does not fit `string`, `bytes`, `list` or `map`, so a `null` `CelList` that is bound to a variable of the type `list(dyn)` is `BindingTypeMismatch` with the type `null_type` when the variable is read.

An array, a list, a set or a dictionary of .NET as a value of a binding or a result of a function, a class, a structure or an interface of the application, and a `JsonElement` enter the expression by the rows of the sections [Objects and collections](#objects-and-collections) and [`JsonElement`](#jsonelement). An application that needs a collection outside those rows passes it as a `CelList` or a `CelMap`, made by `CelList.CreateView` or `CelMap.CreateView` with a converter of its elements.

## Objects and collections

These rows apply wherever the rows above do: a binding, `AddVariable<T>`, and the arguments and the results of the functions of the application.

| .NET type | CEL type | How it is read |
| :- | :- | :- |
| a class, `record class`, structure, `readonly struct`, `record struct` or interface that is not in `System` or its namespaces, and not in this library | an object type | the instance itself, as a value of the kind object, without a copy; a structure is boxed once when the value enters. `AddVariable<T>` and the delegate forms of `AddFunction` take the object type that a type source describes for exactly that .NET type, resolved when the environment is built; a type that no source describes is `TypeNotDeclared` (4008) |
| a carrier class of a type described at run time | the object type that the application declares for the variable | `AddVariable("deal", deal.Type)` declares the variable and `CelBindings.Add("deal", carrier)` binds the carrier; the carrier is the .NET type of no description, so `AddVariable<TCarrier>` is `TypeNotDeclared`. See [Types described at run time](runtime-types.md) |
| `X[]`, `IReadOnlyList<X>`, `IList<X>`, `List<X>`, `ImmutableArray<X>`, `ImmutableList<X>`, `ReadOnlyCollection<X>` | `list(E)`, `X` to `E` by the rows above | a lazy view: an element is converted at each read, access by index takes constant time, nothing is copied. A `null` reference is the value `null` |
| `IReadOnlySet<X>`, `ISet<X>` | `list(E)` | a copy that is made when the value enters the expression and sorted in the order of CEL: the order of a set depends on its hashes, and the result must not. An element that CEL cannot order — a NaN, a `null`, kinds that cannot be compared — and two elements that are equal in CEL are an `ArgumentException` of `CelBindings.Add`, and the error `InvalidArgument` (3008) when the set is the result of a function |
| any other `IReadOnlyCollection<X>`, such as `Queue<X>` | `list(E)` | a copy in the order of enumeration, made when the value enters the expression |
| `IReadOnlyDictionary<K, X>`, `IDictionary<K, X>`, `Dictionary<K, X>` | `map(K', E)`, `X` to `E` by the rows above | a lazy view that finds a key with one lookup in the dictionary and converts a value at each read. The order of enumeration is that of the dictionary for `Dictionary`, `OrderedDictionary`, `SortedDictionary`, `SortedList` and `ImmutableSortedDictionary`, and ascending by key for every other dictionary |

The keys `K` of a dictionary and their CEL types: `string` is `string`; `Guid` is `string`, written in the format `D` in lower case; `char` is `string` of one UTF-16 unit, found only by a string of exactly one unit that is not a surrogate, and a key that is a lone surrogate gives an error value `InvalidArgument` when the dictionary is enumerated, as an element of a list that is a lone surrogate does; `long` and `int` are `int`; `ulong` and `uint` are `uint`; `bool` is `bool`. The integers wider than 64 bits are no keys.

A key is found back from the CEL key. A CEL key of another kind than the key type gives, or one outside its range, finds nothing and is not an error; numeric keys meet on one number line, so a dictionary over `int` finds the key `1` by `1`, `1u` and `1.0`. A `Guid` key is found only by its canonical string: 36 characters, the format `D`, lower case, exactly the string that the enumeration gives. A string in upper case, with braces, or in the formats `N`, `B` or `P` finds nothing, so a map of `Guid` keys behaves as a map of its canonical strings.

**Which types the rows take.** The generic inputs — `AddVariable<T>`, `CelBindings.Add<T>`, the delegate forms of `AddFunction` and the result of a typed delegate — take a closed list of collections one step deep, because a closed generic type that is known only at run time cannot be built under Native AOT:

- `X` of an array, a list, a set and a collection, and the value of a dictionary, is one of `bool`, `long`, `int`, `ulong`, `uint`, `double`, `string`, `Guid`, `char`, `Int128`, `UInt128`, `BigInteger`, `DateOnly`, `TimeOnly`, `byte[]`, `ReadOnlyMemory<byte>`, the `Nullable<>` of those, `CelValue`, `object`, `CelList`, `CelMap` and `JsonElement`;
- a dictionary is an `IReadOnlyDictionary<K, X>`, an `IDictionary<K, X>` or a `Dictionary<K, X>`; another dictionary class, such as `ImmutableDictionary<K, X>`, `SortedDictionary<K, X>` or `ReadOnlyDictionary<K, X>`, is outside the rows and is passed with the type of an interface or as `object`;
- the key `K` of a dictionary is one of `string`, `Guid`, `char`, `long`, `int`, `ulong`, `uint` and `bool`;
- the element of an array, an `IReadOnlyList<X>`, an `IList<X>` and a collection without an index is also a class, a record or an interface of the application that is not in `System`: the list is read as a list of `object` and has the type `list(E)` of the object type that a type source describes for that class. An `IList<X>` of such an `X` also has to be an `IReadOnlyList<X>`. A set and a dictionary of such an `X` are outside the rows;
- anything else, such as `IReadOnlyList<IReadOnlyList<long>>`, `IReadOnlyDictionary<string, Order>`, `IReadOnlyList<MyStruct>` or a collection of an enumeration, is outside the rows: `TypeNotDeclared` for `AddVariable<T>` and the delegate forms of `AddFunction`, `ImplementationSignatureMismatch` (4011) for the result of `AddFunctionImplementation<…, TResult>`, and an `ArgumentException` for `CelBindings.Add<T>`. The application passes such data as a `CelList` or a `CelMap` that `CelList.CreateView` or `CelMap.CreateView` makes with a converter. The same list gives the results of `Compile<T>` below, where a class of the application is not an `X` either.

**Error elements.** An element of a collection of the application, and a value of its dictionary, can be an error value, as a converter or an exception of the collection gives: an exception of a view of the application is the error `ApplicationException` (3014) where the element is read. Such an element is not a mismatch of type. An operation that reads it — an index, a key lookup, a comprehension, `in`, equality, the check against a declared type, the conversion of a result — gets the error as the value it reads, with the place of the reading node; when several meet in one check, the first in the order of the walk is returned, a list by index and a map in the order of its iteration. `size` reads no element.

A source that is changed during an evaluation gives an undefined result: a view reads its source at each access.

**A .NET collection in a place of `object`.** A .NET collection — an instance of a type that implements `IEnumerable`, other than `string`, `byte[]`, `CelList` and `CelMap` — is read as a collection only through a row above, with its static type. A binding of the static type `object`, a value in a field or the result of a function that is such a collection is an object. Where the expression reads it — the identifier, the field selection, the call of the function — a type source that describes its exact .NET type or a base class of it makes it an object of that description, even if it is enumerable; otherwise the read is the evaluation error `TypeNotAccessible` (3012) with the .NET type. In a field of a type described over a dictionary it is `FieldTypeMismatch` (3019) with the .NET type. An element of a collection of the application takes none of these rules: it is an object that is described where its description is needed. The way around is a boxed value, `CelValue.FromList(CelList.CreateView(…))`.

## The input of an environment

`CelEnvironmentBuilder.UseInput<TInput>()` declares one .NET type as the input of the environment. Its description comes from a type source added with `AddTypes`, and each CEL field of the description is a variable of the top level of an expression, with the CEL name and the type of the field by the rows above: with `UseInput<Order>()` the expression `total > 100` reads the field `total` of the order. A type that no added source describes is `TypeNotDeclared` (4008) with the kind `input`.

- **One input.** A second, different type is the build error `InputConflict` (4019) that names both types in the order of `string.CompareOrdinal`; the same type again is one declaration. A field with the name of another variable is `DuplicateVariable` (4000), and the message names both sources, the other one and `input {type}`. Variables that are not fields of the input are declared as before and bound by name.
- **Evaluation.** `program.EvaluateInput(order)` and `environment.EvaluateInput<T>("total > 100", order)` take an instance of the input type, or of a type derived from it, or any implementation of an input interface. The fields are read from the instance, lazily and without a copy, through the description of the type, at each read of the identifier; a binding with the name of a field is not used. `null` is an `ArgumentNullException`, an environment without an input type and an instance of another type are an `ArgumentException` named `input`. `Evaluate(bindings)` on a program of an environment with an input leaves the input empty: the first read of a field is the evaluation error `Unbound` (3009) at the identifier.
- **Structures.** `CelProgram<T>.EvaluateInput<TInput>` is generic, so a structure is passed without a conversion to `object` at the call; the one-step call of the environment takes `object` and boxes a structure. A field of the input that has no value is read as for the selection of that field, see [Presence and null](#presence-and-null).
- The description of an environment in JSON does not declare an input type.

## Bindings by the run-time type

`new CelBindings { { "x", x } }` calls `Add<T>`, which converts by the static type. The indexer `bindings["x"] = value` converts by the run-time type, and binds the name or replaces its value:

- a value of the row `object` above is read by its own row, with the rows of `Guid`, bytes, time, `decimal` and `JsonElement` included;
- a list or a dictionary with `string` keys of the closed list above — an array, `List<X>`, `IReadOnlyList<X>`, `ImmutableArray<X>`, `Dictionary<string, X>`, `IReadOnlyDictionary<string, X>` and the other types of those rows, `X` one of the elements listed above — is `list(E)` or `map(string, V)`, a lazy view as with `Add<T>`. A list of objects is such only when its elements are exactly `object`: a `List<Order>` is an object, not a `list(dyn)`;
- any other instance is an object value: an object of the application that a type source of the environment describes is read as that object, also in a place of the type `dyn`; a .NET collection outside the list, such as a `HashSet<X>`, is the evaluation error `TypeNotAccessible` (3012) where the expression reads it;
- the type of the value is checked against the declared type of the variable when the expression reads it: a mismatch is `BindingTypeMismatch` (3011);
- what `Add<T>` refuses, the indexer refuses with the same `ArgumentException`: a `DateTime` that is not of the kind `Utc`, a `char` that is a lone surrogate, an `Int128`, a `UInt128` or a `BigInteger` out of range, a `Decimal128` NaN or infinity, a default `JsonElement`. A value type is boxed by the indexer; for evaluation without allocation use `Add<T>` on bindings that are cleared with `Clear()` and filled again, or the input of the environment.

The getter returns the value as the result `T = object` would give it, see [Results](#results); a name that is not bound is an `ArgumentException`. `Clear()` removes all values and keeps the capacity, so a loop that fills the same bindings allocates for the values only.

## Data of the simple entry

`CelExpression.Evaluate<T>(text, data)` declares the variables of a hidden environment from the types of the data, so it reads only the values that need no type source and no extension set. The list is closed: the checks are `is` checks on the run-time type, without reflection, and a value outside the list is an error, not an evaluation on part of the data.

| Value | CEL type of the variable |
| :- | :- |
| `bool` | `bool` |
| `long`, `int`, `short`, `sbyte` | `int` |
| `ulong`, `uint`, `ushort`, `byte` | `uint` |
| `double` | `double` |
| `string`, `Guid`, `char` | `string` |
| `Int128`, `BigInteger` | `int`; a value out of the range of `long` is an `ArgumentException`, as for `CelBindings.Add` |
| `UInt128` | `uint`; a value above `ulong.MaxValue` is an `ArgumentException` |
| `byte[]`, `ReadOnlyMemory<byte>` | `bytes` (a `byte[]` is bytes, not a list) |
| `DateTimeOffset`, a `DateTime` of the kind `Utc` | `timestamp`; another kind of `DateTime` is an `ArgumentException`, as for `CelBindings.Add` |
| `TimeSpan` | `duration` |
| `JsonElement`, `CelValue` | `dyn` |
| `CelList`, `CelMap` | `list(dyn)`, `map(dyn, dyn)` |
| a list: an array, `List<X>`, `IReadOnlyList<X>`, `ImmutableArray<X>` and the other list rows of the [input table](#input-a-net-type-to-a-cel-type), `X` one of `bool`, `long`, `int`, `ulong`, `uint`, `double`, `string`, `Guid`, `char`, `Int128`, `UInt128`, `BigInteger`, `DateOnly`, `TimeOnly`, `byte[]`, `ReadOnlyMemory<byte>`, their `Nullable<>`, `CelValue`, `object`, `CelList`, `CelMap`, `JsonElement` | `list(E)`, `E` the CEL type of `X`; `list(dyn)` for `object` |
| a dictionary: `Dictionary<string, X>`, `IReadOnlyDictionary<string, X>` and the other dictionary rows with `string` keys, `X` as above | `map(string, V)`, `V` the CEL type of `X`; `map(string, dyn)` for `object` |
| `null` | `dyn`, bound to `null` |

A list of `object` is read only when its element type is exactly `object`: a `List<object>`, an `object[]` or another `IList<object>` that is also an `IReadOnlyList<object>`. A `List<Order>` or an `Order[]` fits `IReadOnlyList<object>` only through covariance and is outside these rows, so an object of the application does not enter through a list of `object`: as a property of an anonymous object it is a list of a class, read by its description (see below). An element of type `object` is read by the row `object` of the input table: in the simple entry no type source exists, so a .NET collection or an object of the application as such an element is the evaluation error `TypeNotAccessible` (3012) when the expression reads it. Pass nested data as `JsonElement`, `CelValue`, `CelList` or `CelMap`.

**A dictionary as data.** A dictionary passed to either overload of `Evaluate<T>` is read as a dictionary: every key is the name of a variable of the top level, and a key that is not an identifier or a qualified name is `InvalidVariableName` (4016). For `IReadOnlyDictionary<string, object?>` the type of each variable comes from the run-time type of its value by the table above; for a dictionary with another value type, such as `Dictionary<string, long>`, all variables have the type of that value type. The order in which a dictionary enumerates does not matter: the hidden environment is found by the names and CEL types of the variables sorted by ordinal comparison, so two dictionaries of the same names and types share one environment.

**An anonymous object.** The properties of an anonymous object are the variables. The source generator of the package reads the call at build time and registers the anonymous type, so the properties are read without reflection and the call works under Native AOT. The generator looks at the **static type** of the argument at the call, not at the type of the parameter, which is `object`:

| The static type of `data` | The generator | At run time |
| :- | :- | :- |
| an anonymous type | registers it in a module initializer: the variables of its properties and the delegate that binds their values; one anonymous type in several calls is registered once | the value is read by the registration |
| a dictionary of the list below | nothing | the dictionary is read as a map of variables |
| a type parameter, `object`, a class or a structure of the application as the data itself, a dictionary outside the list | the warning [`GPCEL010`](generator-diagnostics.md#gpcel010); for a class or a structure the advice is to pass it as a property of an anonymous object, `new { order }` | `TypeNotDeclared` with the name of the type, unless the value is a dictionary of the list or an anonymous object of a registered type |

The registry is keyed by the type, so a call through a generic method or an `object` works when the same anonymous type — the same property names, types and order — is passed directly to `CelExpression.Evaluate` elsewhere in the same assembly. The generator finds a call by the method, so a full name, `using static` and an alias are recognized, and a call through a delegate to the method is not.

A property of an anonymous object has one of these types; any other type is the error [`GPCEL011`](generator-diagnostics.md#gpcel011) with the name and the type of the property:

- `bool`, `long`, `int`, `short`, `sbyte`, `ulong`, `uint`, `ushort`, `byte`, `double`, `string`, `Guid`, `char`, `Int128`, `UInt128`, `BigInteger`, `byte[]`, `ReadOnlyMemory<byte>`, `DateTimeOffset`, `DateTime` of the kind `Utc`, `TimeSpan`, `JsonElement`, `CelValue`, `CelList` and `CelMap`, with the CEL types of the rows above;
- `Nullable<X>` of a value type of that list;
- `X[]`, `List<X>`, `IReadOnlyList<X>` and `ImmutableArray<X>` as a `list`, and `Dictionary<string, XV>` and `IReadOnlyDictionary<string, XV>` as a `map` with string keys, where `X` and `XV` are `bool`, `long`, `int`, `ulong`, `uint`, `double`, `string`, `Guid`, `char`, `Int128`, `UInt128`, `BigInteger`, `byte[]`, `ReadOnlyMemory<byte>`, `CelValue`, `CelList`, `CelMap`, `JsonElement`, `object` or a `Nullable<>` of the value types among them;
- a class, a structure or an interface of the application, and the same six forms of a collection of one — see "Classes of the application" below.

A nested anonymous object, `object`, a type that a type context cannot describe (a delegate, `Uri` and the other types of `System` without a row), `float`, `decimal`, `DateOnly`, `TimeOnly`, an enumeration and a collection outside the forms above are not on the list: build an environment with a type source and `UseInput<T>` for them. The name of a property is a variable of the top level, so it has to be an identifier of CEL: a reserved word such as `for` is the error `GPCEL011`.

**Classes of the application.** A property whose static type is a class, a structure or an interface of the application, or a `Nullable<>` of a structure, is a variable of an object type, and a property that is an `X[]`, a `List<X>`, an `IReadOnlyList<X>`, an `ImmutableArray<X>`, a `Dictionary<string, X>` or an `IReadOnlyDictionary<string, X>` of such a type `X` is a `list(X)` or a `map(string, X)`. The source generator creates the description of the type and of the types its members reach in the assembly of the application, with the rules of a [type context](#objects-and-collections) and its default options: the field names are the member names in `camelCase`, the attributes of `System.Text.Json` are honoured, and the public instance members are read. A member that a context leaves out is left out here too (the warning [`GPCEL002`](generator-diagnostics.md#gpcel002), and `FieldNotAccessible` when an expression reads it). One description is created in the assembly for a type however many calls reach it, and the hidden environment of a call has only the descriptions that the properties of its anonymous object reach. The object is read where the expression reads it, by reference and without a copy; a collection is a lazy view over the list or the dictionary of the application.

- An element or a value is read by the members of its **declared** type `X`: an instance of a derived class in a `List<Contact>` is a `Contact`, and a member that only the derived class has is the checking error `NoSuchField`.
- A `null` element is the value `null` when the type argument is annotated nullable (`List<Customer?>`) or the project has no nullable context, and the evaluation error `UnexpectedNull` (3017) when the expression reads it otherwise, at the index or the variable of a macro that reads it. The read of the variable itself does not check the elements: `size(strict)` counts a `null` element, and `strict.exists(c, …)` that stops before it does not see it. A `null` collection and a `default` `ImmutableArray<X>` are `UnexpectedNull` when the expression reads the variable.
- A collection of collections (`List<List<X>>`) is read by the same rule at each level.
- A class that is the data itself (`Evaluate(text, order)`), an object in a dictionary of the data and an object in a place of type `object` are not described: the first is the warning `GPCEL010` and `TypeNotDeclared`, the others `TypeNotDeclared` and `TypeNotAccessible`. Pass the object as a property, `new { order }`, or build an environment with `UseInput<T>`.
- A type that no context can describe, a message of protobuf and a type that is not accessible from the created code are the error `GPCEL011`. At most 250 types are described in one assembly (`GPCEL009`).

**Errors.** Every error is a `CelException` with all the errors found; a failed build of the hidden environment is not cached. A value of a type outside the list is `TypeNotDeclared` (4008) with the full name of the .NET type: for a dictionary, with the name of the key; for an object passed as `data` that is not a dictionary and not a registered anonymous type, with the name `data`. That covers a class or a structure of the application as the data itself or as the value of a dictionary, a `decimal`, a message of protobuf, a `float`, an enumeration, a set, a dictionary with keys that are not `string` and a collection of an element type outside the list. The advice in the message is to build a `CelEnvironment` with a type source or an extension set, for `decimal` with the set `decimal`. For an anonymous type that no call registered, the name is the one the compiler gave it, `<>f__AnonymousType…`, and the advice is to pass the anonymous object to `Evaluate` directly or to pass a dictionary. The hidden environment has the standard library version 1 and no extension set, so a function of a set, such as `upperAscii()`, is `UndeclaredReference` (2000).

## The type of an object

| Where the value enters the expression | The CEL type of the object |
| :- | :- |
| a variable, a field or an element with a static type | the type of the place: an instance of `Dog` in a member of the type `Animal` is an `Animal`, for reading fields and for `type()` |
| a place of the type `dyn`: `object`, a `dyn` variable | by the exact .NET type of the instance, then by its base classes; interfaces are not considered |
| a value of the type `dyn` whose .NET type no source describes | the error `TypeNotAccessible` (3012) with the name of the .NET type, at the node that needs the description: a field selection, `has()`, `type()`, `==`, `!=` or `in` on an object. Reading a value and passing it on need no description, so an instance inside a list or in a `dyn` binding fails only where it is used |
| an object that the application puts into a `dyn` place around the declarations | the application wraps it itself: `CelValue.FromObject(type, instance)`, which throws `ArgumentException` for an instance that does not belong to the type |

A bare instance in a place declared with an object type is the value of that type when it belongs to it: an instance of the .NET type of the description, or of its carrier class. This also looks through the lazy view of a dictionary: an `IReadOnlyDictionary<string, object?>` bound to a variable of a type described over a dictionary is the carrier of that type. When the description of the instance is not the declared type, which is always so for a type described at run time, the evaluation pairs the instance with the declared type; this is one allocation of at most 64 bytes, inside the unit of the read. An application avoids it by binding `CelValue.FromObject(type, carrier)`. A value that the application made with `CelList.CreateView`, `CelMap.CreateView` or `CelValue.FromMap` is a value of the application whose converter decides its values, and the rule does not look through it.

`type(v)` of an object is its object type, and type values compare by kind and name: `type(deal) == acme.crm.Deal`. Two objects are equal when they have the same description and the equal fields, and objects of different descriptions are not equal; see [Types described at run time](runtime-types.md#equality-of-objects). Checking a value against a type never gives `TypeNotAccessible`: an instance that no source describes and that does not belong to the declared type is a mismatch of that place — `BindingTypeMismatch` for a variable, `FieldTypeMismatch` for a field, `EvalNoMatchingOverload` for an argument, `ImplementationResultMismatch` for a result.

## `JsonElement`

The mapping follows the language definition, "JSON Data Conversion". The static type of `AddVariable<JsonElement>("payload")` is `dyn`. An application can declare a more exact type, such as `map(string, dyn)`; a `JsonElement` of another kind is then the error `BindingTypeMismatch`.

| `JsonValueKind` | CEL type | How it is read | Errors |
| :- | :- | :- | :- |
| `Null` | `null_type` | — | — |
| `True`, `False` | `bool` | — | — |
| `Number` | `double` | by `TryGetDouble`. An integer of JSON is a `double` too, as in the language definition and in cel-go; `int(payload.qty)` converts it explicitly | a number that is not a finite `double` is the error `ConversionRange` (3007) |
| `String` | `string` | a new string at each read, which the [cost](cost.md#data-of-the-application) counts | — |
| `Array` | `list(dyn)` | a lazy view of the element: count, index and enumeration in the order of the document | — |
| `Object` | `map(string, dyn)` | a lazy view of the element; a key is found by an ordinal comparison that distinguishes case, and the enumeration is in the order of the properties of the document | a repeated property name is the error `DuplicateMapKey` (3010) in every operation that touches that name |
| `Undefined` (`default(JsonElement)`) | — | — | a member, an element or the result of a function is the error `InvalidArgument` (3008) with the name; a binding is an `ArgumentException` of `CelBindings.Add` |

**Repeated names.** A key lookup — an index, a selection, `has()` — compares the key with every property name of the object, escape sequences decoded, and counts the matches: none is no key, one is the value, two or more are `DuplicateMapKey` with that key. `size`, enumeration, `in` and equality check the names of all properties for a repeat before they give their result, and the first name in the order of the document that repeats an earlier one is the key of the error. A name that is written with an escape sequence and the same name written without it are a repeat. A key that is not a `string` finds nothing. A JSON object equals a map by the rule of maps, with this lookup.

`has(payload.f)` tells whether the object has the key `f`. A document that the application disposed gives `ObjectDisposedException` from the `JsonElement`, which is the error `ApplicationException` (3014); the documentation of the application's code must keep the document until the evaluation ends.

`JsonElement` is never a result: the reverse mapping is ambiguous for `int`, `uint` and `bytes` and needs a new document, so a JSON value is given by the rows of `list`, `map` and the simple types in the results below. No type provider is needed for it: the values are `map`, `list` and simple values.

### Time

**Time.** A `DateTimeOffset` converts exactly, by its moment in UTC; its offset is not kept, and no zone or clock of the machine is read. A `DateTime` is a moment only when its kind is `Utc`; a `DateTime` of the kind `Local` or `Unspecified` would depend on the zone of the process, so it is refused: `CelBindings.Add` throws `ArgumentException` that names the kind, also when the `DateTime` is boxed as `object`, because the value becomes a CEL value at once. Read lazily — a field of an object, an element of a collection of the application, the result of a typed delegate — such a `DateTime` is the evaluation error `InvalidArgument` (3008) `invalid argument to '<name>': a DateTime of the kind <kind> is not an instant in UTC` at the node that reads it. A `TimeSpan` outside the range of `duration` ([Limits](limits.md#values)) is the evaluation error `ConversionRange` (3007), `<ticks> ticks is out of the range of duration`, where the variable is read.

CEL has no wrapper of time, so `DateTimeOffset?`, `DateTime?`, `TimeSpan?`, `CelTimestamp?` and `CelDuration?` have the CEL type of the value: `AddVariable<DateTimeOffset?>("t")` declares `timestamp`. A `null` bound to such a variable is the value `null`, which fits neither `timestamp` nor `duration`: `BindingTypeMismatch` (3011) at the first read. A typed delegate that returns such a `null` is `ImplementationResultMismatch`.

A time value is a scalar. In a collection it goes through `CelList`, `CelMap`, `CelValue` or `object` (boxed `DateTimeOffset`, `DateTime`, `TimeSpan`, `CelTimestamp` or `CelDuration`); a typed collection of time such as `IReadOnlyList<DateTimeOffset>` is not one of the rows: `AddVariable<T>` is `TypeNotDeclared` and `CelBindings.Add<T>` an `ArgumentException`. A field of the type `timestamp` or `duration` of a type described at run time reads `CelValue.FromTimestamp(…)` or `CelValue.FromDuration(…)`, which allocates nothing.

### Decimal

`System.Decimal` and, on .NET 11, `Decimal128` are the CEL type `decimal`. The value is a `System.Decimal` on .NET 10 (a coefficient of 96 bits, the exponents -28 to 0) and an IEEE 754 decimal128 number on .NET 11 (34 significant digits); the type exists in an environment that has the extension set `decimal`, on both targets, and [Decimal](decimal.md#same-and-different-on-the-two-targets) says what differs.

- **Input.** A `Decimal128` keeps its coefficient, its exponent and the sign of its zero, so `1.50` and `1.5` are the same number with different digits, and `-0` stays a negative zero. A `System.Decimal` has at most 29 digits and a scale of at most 28, which fit the 34 digits of .NET 11 and are the value itself on .NET 10; its scale is the exponent, and the sign of its zero is kept. `Decimal128?` and `decimal?` have the CEL type of the value, since CEL has no wrapper of `decimal`: a `null` bound to such a variable is the value `null`, which fits no decimal, so it is `BindingTypeMismatch` (3011) at the first read. The static `null` is assignable to the type `decimal`, as it is to every abstract type, so `price == null` is type-checked and is `false`.
- **A NaN and an infinity** are no values of CEL. `CelBindings.Add` of a `Decimal128` or a `Decimal128?` that is one throws `ArgumentException`. A member of an object, the result of a typed function and a boxed value in a place of type `dyn` are the evaluation error `ConversionRange` (3007), `NaN is out of the range of decimal` (`+Inf` and `-Inf` the same way); the node that reads the value gives it its place.
- **Typed collections.** `IReadOnlyList<Decimal128>`, `IReadOnlyList<decimal>`, `IReadOnlyDictionary<string, Decimal128>`, an array or a set of decimals is not one of the rows, as a typed collection of time is not: `AddVariable<T>` is `TypeNotDeclared` and `CelBindings.Add<T>` an `ArgumentException`. A decimal goes into a list or a map as `CelValue.FromDecimal(…)` in `CelList.Create` or `CelMap.Create`, or boxed in an `IReadOnlyList<object>`. `CelList.CreateSorted` orders the elements of a set of decimals by the number; two elements that are equal as numbers, such as `1.5` and `1.50`, are an `ArgumentException`, as `0.0` and `-0.0` of a `double` are.
- **A place of type `dyn`.** A boxed `Decimal128` or `System.Decimal` there is a decimal wherever the environment has the extension set, and the error `TypeNotAccessible` (3012) at the node that reads it where it has not.
- **Result.** A `decimal` becomes a `System.Decimal` with the scale of the value: on .NET 10 as it is, on .NET 11 rounded half to even to 28 places and 96 bits when it has more; on .NET 11 it becomes a `Decimal128` exactly. A value outside the range of `System.Decimal`, such as `1E+29` (it exists on .NET 11 only), is `ResultConversion` (3015) at the root, and `ArgumentConversion` (3024) for a parameter of a typed delegate. There is no row for `double`: `Compile<double>` of a decimal expression is `ExpectedTypeMismatch`, and `double(x)` is the only way from a decimal to a `double`.

Without the extension set the same declarations and values have these outcomes:

| Declaration or value | Without the set, on both targets |
| :- | :- |
| `AddVariable<System.Decimal>` (and `AddVariable<Decimal128>` on .NET 11), a delegate with such a parameter or result | `TypeNotDeclared` (4008), `…; add the extension set 'decimal'` |
| a field of the type `System.Decimal` or `Decimal128` of an object, selected in an expression | `FieldNotAccessible` (2007) at the selection, with the name of the set |
| a boxed `System.Decimal` or `Decimal128` in a place of type `dyn` | `TypeNotAccessible` (3012) at the node that reads it |

## Optional values

The type `optional_type(E)` of the set [optional](extensions.md#set-optional-version-2) is `CelOptional<X>` in .NET, `E` and `X` by the rows of this page. A declaration `AddVariable<CelOptional<long>>` is the CEL type `optional_type(int)` and needs the set; without it the build error is `TypeNotDeclared` (4008), `…; add the extension set 'optional'`. A `CelOptional<X>` in a place of type `dyn`, or as an `object`, has the type `optional_type(dyn)`.

- **No value and the value `null` differ.** `default(CelOptional<X>)` is `optional.none()`, and `new CelOptional<string?>(null)` has a value, `null`, as `optional.of(null)` does. The same holds on the way out: `optional.none()` is `default`, and `optional.of(null)` read as `CelOptional<string>` is a structure with `HasValue` true and a `null` value. The value `null` itself is no optional: it converts to no `CelOptional<X>`.
- **The held value is read as an element of a copy is read.** The row of `X` converts it when the result is made, and a refusal of that row is `ResultConversion` at the root. A held `null` is accepted where `X` is `string`, `byte[]`, `CelList`, `CelMap`, `CelType` or a `Nullable<>`, and refused where it is `long`, `int` or `ReadOnlyMemory<byte>`. The text of the error names the held value: it begins `result of type 'optional_type(string)' cannot be converted to .NET type` for a held string and a `CelOptional<long>`.
- **An optional has no view.** A held list or map is a lazy view or an immutable copy by the rules of [Results](#results): `CelOptional<IReadOnlyList<long>>` over a value of type `optional_type(list(int))` holds a view, and `CelOptional<IReadOnlyList<int>>` a copy made when the evaluation ends. The copy is not charged.
- **Nesting.** `CelOptional<CelOptional<long>>` keeps both levels: `optional.of(optional.none())` is a structure that has a value, and the value is the empty structure. A collection of optionals, such as `IReadOnlyList<CelOptional<long>>`, is not one of the rows; go through `CelList` or `CelValue`.
- **`object` and `CelValue`.** With `T = object` the result is a `CelOptional<object?>` whose held value is the natural mapping of its kind; with `T = CelValue` it is the value as it is, of the kind `Optional`, read by `CelValue.TryGetOptional`.
- **A binding whose held value does not convert** is an error value where the variable is read, as any other value that cannot enter the expression is: `CelBindings.Add` of a `CelOptional<X>` whose `X` has no row is an `ArgumentException`.

## Object literals

An expression creates an instance of a .NET type with the syntax of a message literal, `acme.Money{amount: 10.5m}`, when the type context lists the type with `[CelObject(typeof(Money), AllowObjectLiterals = true)]`. A type that is only reached through the members of another type, and a type listed without the argument, is the type checking error `TypeNotConstructible` (2008). A type that the generated code cannot create is the build error [`GPCEL012`](generator-diagnostics.md#gpcel012).

The generated code calls a public constructor without parameters or, when there is none, the only public constructor whose parameters are members of the type (the name matches ignoring case, as in a positional `record`). A parameter that the literal does not set gets its default value; a parameter without one is a required field. Then it sets the members that the literal names: a property with a public `set` or `init` accessor, or a public field that is not `readonly`. A member that the literal does not name keeps the value that the constructor and the initializers gave it. No reflection is used, so literals work under trimming and Native AOT.

| Member | What a literal does |
| :- | :- |
| a `required` member | it is a required field: the literal must name it, otherwise the type checking error `RequiredFieldNotSet` (2011) names the type and the field |
| an `init` member that is not `required` | it is set after the constructor, through its `init` accessor; a member that is not named keeps its initializer |
| a member with no public `set` or `init`, a private `set`, and a member of a type that has no row below | a literal that names it is the type checking error `FieldNotAccessible` (2007) with the reason `cannot be set by an object literal` |
| a member of an enumeration, `object`, `JsonElement`, `Decimal128` (a type of `net11.0`), a set (`HashSet<T>`, `ISet<T>`) or a collection of collections | not set by a literal either: the same error, because the rows below do not create it (an enumeration is not one of the types that an argument of a function of the application can have) |

A value is converted by the rows of the input table in the other direction: `int` and `uint` to the integer type of the member, `double` to `double`, `float` and `Half`, `string` to `string`, `char` (one UTF-16 code unit), `Guid` and the strings of the type, `bytes` to `byte[]` and `ReadOnlyMemory<byte>`, `timestamp` and `duration` to the time types, `decimal`, `date` and `time_of_day`, an `int` to `Int128` and `BigInteger`, a `uint` to `UInt128`, an object of the context whose .NET type fits the member, `Nullable<T>` of these (`null` is no value), and `T[]`, `List<T>`, `IReadOnlyList<T>`, `IList<T>`, `ImmutableArray<T>`, `Dictionary<K, V>` and `IReadOnlyDictionary<K, V>` of these, one level deep. A value that does not fit — an `int` outside the range of an `int` member, a string that is not one code unit for a `char` — is an evaluation error of the field, `ConversionRange` (3007) or `InvalidArgument` (3008), never a truncated number. An exception of the constructor or of a setter is `ApplicationException` (3014).

A literal costs 1 + n for n fields and 1 for each element and pair of a collection that the generated code copies; the code of the application is not charged.

## Protobuf messages

The package `Great.Parts.Cel.Protobuf` describes the messages of `.proto` files, and a message enters an expression as the instance of its generated class, as an object of the rows above, without a copy. The fields of a message are read by these rows; the page [Protobuf messages](protobuf.md) has the details, the presence rules, the object literals, `Any` and the equality of messages.

| Protobuf field | CEL type | Value |
| :- | :- | :- |
| `int32`, `sint32`, `sfixed32`, `int64`, `sint64`, `sfixed64` | `int` | the number |
| `uint32`, `fixed32`, `uint64`, `fixed64` | `uint` | the number |
| `float`, `double` | `double` | a `float` is widened |
| `bool`, `string`, `bytes` | `bool`, `string`, `bytes` | as they are; `bytes` is the memory of the message, without a copy |
| an enumeration, `google.protobuf.NullValue` included | `int` | the number, also one that the enumeration does not declare; `NULL_VALUE` is 0 |
| a message `M` | the object type `M` | the instance; a field that is not set is an empty message, and `has()` tells the two apart |
| `repeated T` | `list(T)` | a view over the field, without a copy |
| `map<K, V>` | `map(K, V)` | a view over the field, in the order of insertion |
| `google.protobuf.Any` | `any` | the unpacked content; a field that is not set is `null`; an `Any` that cannot be unpacked is `InvalidAny` (3020) |
| `google.protobuf.Value` | `dyn` | by its kind: `null`, `double`, `string`, `bool`, `map(string, dyn)` or `list(dyn)`; a `Value` without a kind and one that is not set are `null` |
| `google.protobuf.Struct`, `google.protobuf.ListValue` | `map(string, dyn)`, `list(dyn)` | views, read only |
| `google.protobuf.Timestamp`, `google.protobuf.Duration` | `timestamp`, `duration` | the time value; a field that is not set is `1970-01-01T00:00:00Z` and `0s`; a value outside the range of CEL is `ConversionRange` (3007) |
| a wrapper such as `google.protobuf.Int64Value` | `wrapper(int)`, `wrapper(uint)`, `wrapper(double)`, `wrapper(bool)`, `wrapper(string)` or `wrapper(bytes)` | the value, or `null` for a field that is not set; a wrapper that is set to the default reads the default |

The values of the known types are never objects: a .NET value of the type `Timestamp`, `Int32Value`, `Struct` or `Any` is not described, so `AddVariable<Timestamp>` is `TypeNotDeclared` (4008), and such a value in a `dyn` place is `TypeNotAccessible` (3012). An application holds an `Any` as data in a field of a message. The result of an expression that is a message is converted to the generated class by the row of an object type.

## Types that are not read

A type in the namespace `System` or in a namespace below it that has no row on this page is not read. It is `TypeNotDeclared` for `AddVariable<T>` and the delegate forms of `AddFunction`, and an `ArgumentException` for `CelBindings.Add<T>`: its members would be read as data by a random set of properties, or reading them would run code or input and output. They include:

| Type | Why | What to do |
| :- | :- | :- |
| a class, a structure or an interface of `System` without a row: `Uri`, `Version`, `IPAddress`, `Regex`, `Exception`, `CultureInfo`, `CancellationToken`, `KeyValuePair<K, V>`, `ValueTuple<…>`, `Tuple<…>` | read as an object, it would be a random set of properties | a string, or a type of the application with the fields that are needed |
| `Task`, `Stream`, delegates, `Type`, pointers | not data: reading would run code of the application or input and output | — |
| `IEnumerable<T>` that is not an `IReadOnlyCollection<T>`, and the collections without a type of elements (`ArrayList`, `Hashtable`) | the size and the index are unknown, and the enumeration may never end or may have side effects | an array or a list |
| `JsonDocument`, `JsonNode` | a `JsonDocument` is disposed by the application and a `JsonNode` can be changed | the `RootElement` as a `JsonElement` |

A `string`, a `Guid`, an enumeration, the collections and the types of the rows above are read through their own rows, and the classes of the application that are not in `System` are objects.

## Types of a type context

A class, a structure or an interface that a type context lists with `[CelObject]`, or that a member of a listed type reaches, is described by the source generator as an object type; the page [Source generator diagnostics](generator-diagnostics.md) has what the generator reports. It reads a member by a direct access, without reflection, so the descriptions work under trimming and Native AOT. The members that become fields are the public instance properties with a public getter and the public instance fields, including the inherited ones, except indexers, static members, members of a `ref struct` type and members that an interface implements explicitly. A member whose .NET type the rows below do not read is left out with the warning `GPCEL002`, and selecting it is the type checking error `FieldNotAccessible` (2007) with the reason; a member that `[CelIgnore]` or `[JsonIgnore]` hides is no field, and selecting it is `NoSuchField`. The name of a field is given in [Names of fields](#names-of-fields).

The value of a field is read at each selection by these rows. The CEL type is that of the rows above; which of `string` and `wrapper(string)` a member has comes from [Presence and null](#presence-and-null).

| .NET type of the member | CEL type of the field | The value of the field |
| :- | :- | :- |
| the numbers, `bool`, `Guid`, an enumeration, `byte[]`, `ReadOnlyMemory<byte>`, `CelTimestamp`, `DateTimeOffset`, `DateTime`, `CelDuration`, `TimeSpan`, `CelValue`, `object`, `JsonElement`, `CelList`, `CelMap` | as in [Input](#input-a-net-type-to-a-cel-type) | by the row of the input table, without a copy; a `Guid` allocates its string of 36 characters and a `JsonElement` is boxed, which the [cost](cost.md#data-of-the-application) counts. A `DateTime` of a kind other than `Utc` is `InvalidArgument` (3008); a `TimeSpan` out of the range of `duration` and an enumeration over `ulong` above `long.MaxValue` are `ConversionRange` (3007); each error names the type and the field |
| `string` or `byte[]` annotated as not null | `string`, `bytes` | as above; a `null` is the error `UnexpectedNull` (3017) |
| `string?` or `byte[]?`, and `string` or `byte[]` in a project whose nullable context is off | `wrapper(string)`, `wrapper(bytes)` | as above; a `null` is the value `null` |
| `Nullable<X>`, `X` a number, `bool`, `Guid`, an enumeration or `ReadOnlyMemory<byte>` | the wrapper of the CEL type of `X` | the row of `X`; no value is the value `null` |
| `Nullable<X>`, `X` `DateTimeOffset`, `DateTime`, `TimeSpan`, `CelTimestamp` or `CelDuration` | the type of `X` | the row of `X`; no value is `UnexpectedNull`, since CEL has no wrapper of time |
| `Nullable<X>`, `X` `Decimal128` or `System.Decimal` | `decimal` | the row of `X`; no value is `UnexpectedNull`, since CEL has no wrapper of `decimal`. `Decimal128` is a row on .NET 11 only; a `System.Decimal` member is read on both targets |
| `Nullable<CelValue>`, `Nullable<JsonElement>` | `dyn` | the row of `CelValue` or of `JsonElement`; no value is the value `null`, since `dyn` takes `null`, and `has()` is false |
| `Nullable<X>`, `X` a structure of the context | the object type | as a structure below; no value is the value `null` |
| a class, a `record class` or an interface | the object type | the instance itself, without a copy; the evaluation pairs it with the description of the declared type where that is needed ([The type of an object](#the-type-of-an-object)). A `null` is the value `null` where the position is nullable and `UnexpectedNull` where it is not |
| a structure or a `record struct` | the object type | the instance, boxed once: one allocation, which the [cost](cost.md#data-of-the-application) counts by the size of the structure |
| a message class of protobuf, also as an element or a value | the type of the message, by its full protobuf name | the instance, as a class. The description comes from a provider of `Great.Parts.Cel.Protobuf` that the application adds with `AddTypes`; an environment that adds the context without it is `TypeNotDeclared` (4008) at `Build` for each field that names the message |
| a collection or a dictionary | `list(E)`, `map(K', E)` | the rows below |

A member that is a collection or a dictionary is read by the rows of [Objects and collections](#objects-and-collections), by the interfaces of its declared type, the first row that applies:

| Declared type | The value of the field |
| :- | :- |
| an array, or a type that implements `IReadOnlyList<X>`: `IReadOnlyList<X>`, `List<X>`, `ImmutableList<X>`, `ReadOnlyCollection<X>` | a lazy view over the member: one object, nothing is copied |
| `ImmutableArray<X>` | a lazy view over the array that the structure holds, without a copy and without a box. A `default` array has no length: it is `UnexpectedNull` and `has()` is false. `ImmutableArray<X>?` is present only with a value that is not `default` |
| another structure that implements `IReadOnlyList<X>` | a lazy view over the boxed structure: the box and the view |
| a structure that implements only `IList<X>`, a set interface, `IDictionary<K, X>` or `IReadOnlyCollection<X>` | read as the collection of its family, by the row of that family, over the box of the structure; the box is made once. A structure has no `null`, so the member is never `UnexpectedNull` for being `null` and `has()` is true |
| `IList<X>` and not `IReadOnlyList<X>` | a lazy view. The check is made at run time on the instance: a `List<X>` or an array declared as `IList<X>` is read as it is, and an instance that implements only `IList<X>` is wrapped in a `ReadOnlyCollection<X>` |
| `IReadOnlySet<X>`, `ISet<X>`, `HashSet<X>`, `SortedSet<X>`, `ImmutableHashSet<X>` | a copy that is made at each read and sorted in the order of CEL, as in [Objects and collections](#objects-and-collections). The elements are numbers, `bool`, `string`, `byte[]`, `ReadOnlyMemory<byte>`, `Guid`, enumerations and time, which CEL orders. A `NaN`, a `null` and two elements that are equal in CEL (`0.0` and `-0.0`) make the read the error `ApplicationException` (3014) with an `ArgumentException` inside. The copy and the sort are charged by the [cost](cost.md#data-of-the-application) at each read |
| any other `IReadOnlyCollection<X>`: `Queue<X>`, `Stack<X>`, `LinkedList<X>` | a copy in the order of enumeration, made at each read and charged by the [cost](cost.md#data-of-the-application) |
| `IReadOnlyDictionary<K, X>`, `Dictionary<K, X>` and every class that implements `IReadOnlyDictionary<K, X>` | a lazy view; the order of enumeration is that of the dictionary for `Dictionary` and the other ordered classes of [Objects and collections](#objects-and-collections), and ascending by key for every other |
| `IDictionary<K, X>` and not `IReadOnlyDictionary<K, X>` | a lazy view. An instance that is a read-only dictionary, such as a `Dictionary<K, X>` declared as `IDictionary<K, X>`, is read as it is and keeps its order; an instance that implements only `IDictionary<K, X>` is wrapped in a `ReadOnlyDictionary<K, X>` and is ordered by ascending key |

A collection that is `null` is `UnexpectedNull` whatever its annotation, because the CEL types `list` and `map` take no `null`, and `has()` is false. The same holds for an element or a value that is a collection, at any depth. The elements and the values follow the rows above at every depth: `List<List<long>>` is `list(list(int))`, `Dictionary<string, List<Order>>` is `map(string, list(Order))`. The exception is an element, a key or a value that is a set, a collection without an index or a structure that is a collection other than `ImmutableArray<X>`: its copy would be made at each read of an element, which the [cost](cost.md#data-of-the-application) does not charge, so the member is left out with `GPCEL002` (`List<HashSet<long>>`, `Dictionary<string, Queue<long>>`; use `List<List<long>>`). An element that is a reference type and has no value is the value `null` where its position is nullable and the error value `UnexpectedNull` otherwise.

An element or a value that is an object has the declared element type of the member: an instance of `Dog` in a `List<Animal>` is an `Animal`, for the fields and for `type()`. The element of a `sealed` class, of a structure and of a message is the instance, and a class that is not sealed is paired with the description of its declared type when the instance is of a derived type, an abstract class and an interface always, one allocation of at most 64 bytes inside the unit of the read. An application that builds a `CelList` itself, with `CelList.Create` or `CelList.CreateView`, puts values of the type that it declares in it: `CelValue.FromObject(animalType, dog)`, with the description from the context.

A read of a number, `bool`, `string`, bytes, time or an object of a sealed class allocates nothing. A read allocates at most one object of at most 64 bytes — a view, a box, a pair — besides the string of a `Guid`, the copy of a set or of a collection without an index, and the second object of a structure that is a collection other than `ImmutableArray<X>` (the box and the view). The box of a structure, the copy of a set and the copy of a collection without an index are charged by the [cost](cost.md#data-of-the-application) beyond the unit of the selection, when the evaluation has a cost limit; the string of a `Guid` is not. No converter of an element is created while a field is read.

## Names of fields

The name of a field is the first of these that applies to its member:

1. `[CelIgnore]` hides the member, and `[CelName("x")]` names it `x`. A name in the `IgnoreMembers` of the `[CelObject]` of a type hides the member of that type with that C# name; it does not hide a member of the same name in another type that the context reaches.
2. Unless `IgnoreJsonAttributes` of `[CelTypeContextOptions]` is set: `[JsonIgnore]` with no condition or with the condition `Always` hides the member, and any other condition does not; `[JsonPropertyName("x")]` names it `x`.
3. The naming policy of `[CelTypeContextOptions]` applied to the C# name of the member. `CamelCase`, the default, and `SnakeCaseLower` give the names of `JsonNamingPolicy.CamelCase` and `JsonNamingPolicy.SnakeCaseLower` of System.Text.Json (`TotalAmount` is `totalAmount` and `total_amount`, `URLPath` is `urlPath` and `url_path`, `ID` is `id`); `AsIs` keeps the name.

A name has to be an identifier, `[_a-zA-Z][_a-zA-Z0-9]*`: a name from `[CelName]` or `[JsonPropertyName]` with a hyphen or a space, and a member without such an attribute whose name has letters outside ASCII, is `GPCEL005` and the member is left out. A word that CEL reserves is a name, and an expression writes it in backquotes, such as ``order.`in` ``. Two members with one name are `GPCEL003`, and the second, in the order of the C# names, is left out.

The name of a type is the `Name` of its `[CelObject]`, or else its full .NET name with the `+` of a nested type written as a dot: `Acme.Order`, `Acme.Outer.Inner`; a type in the global namespace has no prefix. A closed generic type has its definition name, then `_` and the names of its type arguments joined by `_`, each with its dots written as `_` and a primitive by its C# keyword: `Acme.Page<Acme.Order>` is `Acme.Page_Acme_Order` and `Acme.Pair<int, Acme.Tag>` is `Acme.Pair_int_Acme_Tag`. An enumeration has its default name, and the naming policy changes neither the names of types nor the names of the constants of an enumeration. Two types with one name are `GPCEL004`, and `Name` is the way out.

## Presence and null

`has(e.f)` on a field of a type of a type context is whether the member is not `null`, and the getter of a member of a value type is not called:

| Member | `has(e.f)` |
| :- | :- |
| a value type that is not `Nullable<X>`: a number, `bool`, `Guid`, an enumeration, time, `CelValue`, `JsonElement`, `ReadOnlyMemory<byte>`, a structure | true |
| `Nullable<X>` | whether it has a value; for `ImmutableArray<X>?` also that the array is not `default` |
| a reference type: a class, an interface, a message, a collection, `object`, `CelList`, `CelMap` | the reference is not `null` |
| `string`, `byte[]` | the reference is not `null`; an empty string and empty bytes are present |
| `ImmutableArray<X>` | the array is not `default` |

A member that is not `null` by its annotation and is `null` at run time reads as the error `UnexpectedNull` (3017) and has `has()` false. Where a position takes `null` is decided by its nullable annotation, which the project of the application gives: a position annotated `?`, or without an annotation because the nullable context of the project is off, is nullable, and one annotated as not null is not. The rule is the same for a member, an element and a value, at any depth; a key of a dictionary is never nullable. A `string` or `byte[]` position that is nullable has the type `wrapper(string)` or `wrapper(bytes)` and reads `null` as the value `null`; one that is not has the type `string` or `bytes` and reads `null` as `UnexpectedNull`. A collection, and a time type of a `Nullable<X>`, read `null` as `UnexpectedNull` whatever the annotation.

## Functions of the application

| Rule |
| :- |
| `AddFunction(name, delegate)` takes the CEL type of the result from the signature of the delegate by the input rows above, and those of the parameters by the table of the expected types below. The full form, a `CelFunctionDecl`, is for `dyn`, generic types and overloads on a receiver. A type outside the rows is `TypeNotDeclared`. |
| The identifier of the overload that the delegate form declares is the name of the function and the CEL types of the parameters in order, joined with `_`, written without spaces: `isInn_string`, `sum_list<int>`. A function without parameters has the name as its identifier. |
| **The arguments are checked first.** Before the cost function and the implementation, every argument is checked at any depth against the declared type of its parameter, whatever its static type; the type parameters are as `dyn`. An argument that does not fit is `EvalNoMatchingOverload` (3000). So the code of the application gets only values of the declared types. |
| **A value is passed to a parameter by the result rows below.** A lazy view or a copy is chosen by the pair of the declared type of the parameter and the .NET type. A refusal is `ArgumentConversion` (3024) with the names of the function, the overload and the parameter. It is a refusal by the value only: an `int` outside `Int32`, a `uint` outside `UInt32`, or such an element of an `IReadOnlyList<int>`. |
| **The CEL type of a parameter of a typed delegate** is taken from its .NET type by the table of the expected types below, as for `Compile<T>`, and must equal the declared type of the parameter after the type parameters are erased; `dyn` and a type parameter take `CelValue` and `object`. Otherwise the build error `ImplementationSignatureMismatch` (4011) is reported. The same holds for the delegate form of `AddFunction`, so `AddFunction<short, bool>("small", …)` is that error. |
| **Parameters that build:** `IReadOnlyList<long>` (a lazy view) and `IReadOnlyList<int>` (a copy) for `list(int)`; `CelList` for `list(dyn)`; `IReadOnlyList<CelList>` for `list(list(dyn))`; `IReadOnlyDictionary<string, long>` for `map(string, int)`; `long?` for `wrapper(int)`; `string` for `wrapper(string)`; `byte[]` and `ReadOnlyMemory<byte>?` for `wrapper(bytes)`. |
| **A class of the application** as a parameter or as the result of `AddFunctionImplementation<T1, …, TResult>` is the object type that a type source describes for exactly that .NET type, compared with the declared overload when the environment is built; without a description it is `TypeNotDeclared`, not `ImplementationSignatureMismatch`. |
| **A list of a class.** A result `IReadOnlyList<Order>`, `Order[]` or `IList<Order>`, `Order` a class of the application, has the type `list(Order)` with the object type that a type source describes for `Order`, and also fits a declared `list(dyn)`; without a description of `Order` it is `TypeNotDeclared`. As a parameter it is `ImplementationSignatureMismatch` (4011): a list of a class has no expected type, because a view of it would be a closed generic type known only at run time. |
| **Parameters that do not build:** `Guid`, `short`, `sbyte`, `ushort`, `byte`, `nint`, `nuint`, `float`, `Half`, an enumeration and their `Nullable<>`; `IReadOnlyList<short>`; an array; a typed collection deeper than one step, such as `IReadOnlyList<IReadOnlyList<long>>`; `long` for `dyn`; `CelList` and `IReadOnlyList<object>` for `list(int)`, whose expected type is `list(dyn)`; `CelValue`, `object`, `ReadOnlyMemory<byte>` and `long` for a wrapper. |
| **A wrapper takes a reference type.** A declared `wrapper(string)` or `wrapper(bytes)`, for a parameter and for a result, also takes `string` and `byte[]`: the CEL type of those by the table below is the type inside the wrapper. The value `null` passes as the `null` reference. |
| **The result is checked at any depth** against the declared type of the result, after the implementation; the type parameters are as `dyn`, and the type of the node of the call is not checked. A value that does not fit is the evaluation error `ImplementationResultMismatch` (3028) with the names of the function and the overload. A result of the type `dyn` is not checked. A result whose CEL type by the input rows already gives the .NET type of the result is not checked either, such as `Func<long>` for `int`. A `null` reference of `string`, `byte[]`, `CelList` or `CelMap` is checked at the top level, because the input rows read it as the value `null`, which does not fit those types; the error then names the type `null_type`. A result `string` or `byte[]` of a declared `wrapper(string)` or `wrapper(bytes)` is not checked: its `null` fits the wrapper. An error value that the implementation returns spreads as an error value; it is not this error. |
| **Costs.** A copy that is passed to a parameter and the checks of the arguments and of the result are charged on the page [Cost](cost.md#functions-of-the-application). |

## Results

The value of the root is converted to the type `T` by the rows below. A value whose CEL type has no `T` in the column of the allowed types, or a value that the rule of its row does not convert, is the evaluation error `ResultConversion` (3015) at the root of the expression. A `dyn` result takes the type of the value: a string with `T = bool` is that error. There is no conversion between numeric types: a `uint` with `T = long` is `ResultConversion`. `T = Nullable<X>` is allowed for every value type `X` of the rows: a value that is not `null` converts by the row of its type with `T = X`, and `null` is `null`.

| CEL type of the value | Allowed `T` | Rule | Refused |
| :- | :- | :- | :- |
| `bool` | `bool` | as it is | a value of another type |
| `int` | `long`, `int`, `Int128`, `BigInteger` | `long`, `Int128` and `BigInteger` as it is; `int` with a check of the range | outside `Int32` with `T = int` |
| `uint` | `ulong`, `uint`, `UInt128` | `ulong` and `UInt128` as it is; `uint` with a check of the range | outside `UInt32` with `T = uint` |
| `double` | `double` | as it is | a value of another type |
| `string` | `string`, `char` | `string` as it is; `char` only for a string of exactly one UTF-16 unit that is not a surrogate | `T = char` for a string of another length: `ResultConversion` at the root |
| `bytes` | `ReadOnlyMemory<byte>`, `byte[]` | `ReadOnlyMemory<byte>` without a copy; `byte[]` as a copy | a value of another type |
| `timestamp` | `CelTimestamp`, `DateTimeOffset` | `CelTimestamp` exactly; `DateTimeOffset` with offset 0 | `T = DateTimeOffset` when the nanoseconds are not a multiple of 100: `ResultConversion` at the root, never rounded |
| `duration` | `CelDuration`, `TimeSpan` | `CelDuration` exactly; `TimeSpan` exactly | `T = TimeSpan` when the nanoseconds are not a multiple of 100 |
| `date` | `DateOnly`, `DateOnly?` | exactly | a value of another type |
| `time_of_day` | `TimeOnly`, `TimeOnly?` | exactly | a value of another type |
| `decimal` | `System.Decimal`; `Decimal128` on .NET 11 | `System.Decimal` as it is on .NET 10 and rounded half to even to 28 places and 96 bits on .NET 11; `Decimal128` exactly | `T = System.Decimal` outside its range (.NET 11): `ResultConversion` at the root |
| `null_type` | reference types, `Nullable<>`, `object`, `CelValue` | `null`; for `CelValue` the value `null`. `CelEvalResult<T>.Value` is `null` also after `IsSuccess` is checked when the result is `null` for a reference `T`; `GetValueOrThrow()` returns `null` too | `T` a value type without `?` |
| `list(E)` | `IReadOnlyList<X>` with `E` to `X` by this table, one step deep; `CelList` | a lazy view when no element can fail its conversion and the list is a collection of the library, after a check of the value; otherwise an immutable copy made at the end of the evaluation | an element that does not convert to `X`, at the root; a value that fails the check before the view |
| `map(K, V)` | `IReadOnlyDictionary<XK, XV>` with `K` to `XK` and `V` to `XV` by this table, one step deep; `CelMap` | the same | a key or a value that does not convert, or fails the check |
| `type` | `CelType` | the parameters of types are erased at run time: `type([1]) == list` | a value of another type |
| `optional_type(E)` | `CelOptional<X>` with `E` to `X` by this table; see [Optional values](#optional-values) | the empty optional is `default`; an optional that holds a value holds the converted value | a held value that does not convert to `X`, at the root |
| a wrapper such as `wrapper(int)`: a plain value or `null` | `long?`, `int?`, `ulong?`, `uint?`, `double?`, `bool?`, `ReadOnlyMemory<byte>?`, and `string`, `byte[]` | not `null`: by the row of the CEL type of the value with `T = X`, so an `int` with `T = long?` is the same as with `long`; `null` is `null` | by the row of the CEL type of the value |
| any | `CelValue` | as it is | never |
| an object type, also one described at run time | the .NET class, record, structure or interface of the application that the instance is, a base class or an interface of it, and the carrier class `TCarrier` of a type described at run time; `object`; `CelValue` | the same instance, by a test of its type, without reading the description | an instance that is not a `T`, with the name of its description or of its .NET type; the error is never `TypeNotAccessible` |
| any | `object` | the natural mapping: `long`, `ulong`, `double`, `bool`, `string`, `byte[]`, `null`, `CelTimestamp`, `CelDuration`, `System.Decimal` (`Decimal128` on .NET 11), `IReadOnlyList<object?>`, `IReadOnlyDictionary<object, object?>`, the instance of an object, `CelType` | never |

`JsonElement` and unknown values are never a result, and an error is not a value of the result: the errors of an evaluation come as the list of errors of the result.

For `string?` and `byte[]?` the type at run time is `string` and `byte[]`: the annotation does not enter the type argument. A `null` is therefore allowed for a reference `T` by the row `null_type`.

### Typed nesting is one step

`X`, `XK` and `XV` are types of the rows other than `IReadOnlyList<…>` and `IReadOnlyDictionary<…>`. Deeper levels go through `CelList`, `CelMap`, `CelValue` and `object`, at any depth: `IReadOnlyList<CelList>` for `list(list(int))`. The types of the rows are `bool`, `long`, `int`, `ulong`, `uint`, `double`, `string`, `ReadOnlyMemory<byte>`, `byte[]`, the `Nullable<>` of those, `CelValue`, `object`, `CelList`, `CelMap` and `CelType`; `XK` is `long`, `int`, `ulong`, `uint`, `bool`, `string`, `object` or `CelValue`. A class of the application is no `X` either: `IReadOnlyList<Order>` is a `T` outside the rows for `Compile<T>`, and `IReadOnlyList<object>` gives the instances. A deeper typed `T`, such as `IReadOnlyList<IReadOnlyList<long>>`, is a type outside the rows: an `ArgumentException` for a result, and `ImplementationSignatureMismatch` for a parameter of a delegate. The rule is the same under JIT and under Native AOT, because a closed generic type that is known only at run time cannot be built without dynamic code, and a result must not depend on the mode.

### The check before a lazy view

A static type is no guarantee of the value: a function of the application that gives one argument the type of another, such as `like(A, dyn) -> A`, which returns its second argument, makes `like([0], [1, 'a'])` have the type `list(int)` and the value `[1, 'a']`. A lazy view would throw when its element is read after the result is returned, so a collection is converted by these rules:

- a view is built only when no element, key or value can fail its conversion by the pair of the CEL type of the root and the type `X`: `int` to `long`, `uint` to `ulong`, `string` to `string`, `dyn` to `object` and `dyn` to `CelValue` cannot fail; `int` to `int`, `uint` to `uint` and `dyn` to another `X` can. The pair is taken from the static type of the root, not from the expected type: a value of the type `list(dyn)` with `T = IReadOnlyList<long>` is a copy, and a string element is `ResultConversion`;
- only a collection of the library is viewed lazily: a literal, a result of an evaluation, `CelList.Create`, `CelMap.Create`. The copy of any other collection is made, because reading it runs code of the application;
- before a view, the value is checked at any depth against the expected type that the table below gives for `T`, not against the static type of the root, in one pass, without a charge. A value that does not fit is `ResultConversion`. The check names what the view reads: a position that the view gives as `object` or `CelValue` is `dyn`, and one that it gives as `CelList` or `CelMap` is `list(dyn)` or `map(dyn, dyn)`;
- `null` also fits a position that the view gives as `string`, `byte[]`, `CelList`, `CelMap` or `CelType`, because the row `null_type` reads it there as a `null` reference, as a copy does. A position of `ReadOnlyMemory<byte>`, `long`, `int` or another value type does not take `null`; `long?` and the other `Nullable<>` take it as a wrapper does;
- the type in the text of the error is the expected type without that allowance: `list(int)`, never a type with `null` in it. It is the type of the first element, key or value that does not fit, in the order of enumeration: `list(string)` for `like([0], [1, 'a'])` with `T = IReadOnlyList<long>`.

So the check refuses where a copy would refuse and takes what a copy would convert, and the choice between a view and a copy never changes the result. With `T = IReadOnlyList<string>`, both `like([''], ['a', null])` (a view) and `dyn(['a', null])` (a copy) give `['a', null]`; with `T = IReadOnlyList<ReadOnlyMemory<byte>>`, both `like([b''], [b'a', null])` and `dyn([b'a', null])` are `ResultConversion`. At the root nothing is checked: `like([''], ['a', null])[1]` with `T = string` is `null`. `T = object`, `CelValue`, `CelList` and `CelMap` are not checked: they rely on no static type.

## The expected type

The expected type of `Compile<T>` is taken from `T`. An expression whose type is not assignable to it by the rules of type checking is the compilation error `ExpectedTypeMismatch` (2003) with the position. `CelCompileOptions.ExpectedType` sets the type explicitly when `T` says too little, such as `list(int)` with `T = CelValue`; the explicit type must be compatible with `T`, that is, `T` is allowed for that CEL type by the table of the results. A pair that is not compatible, and a `T` outside the rows such as `short`, `Guid` or `IReadOnlyList<Order>`, is an `ArgumentException`, thrown before the text is read. `CelProgram<T>.ResultType` is the CEL type of the result.

| `T` | Expected CEL type |
| :- | :- |
| `bool` | `bool` |
| `long`, `int` | `int` |
| `ulong`, `uint` | `uint` |
| `double` | `double` |
| `string` | `string` |
| `ReadOnlyMemory<byte>`, `byte[]` | `bytes` |
| `CelTimestamp`, `DateTimeOffset` | `timestamp` |
| `CelDuration`, `TimeSpan` | `duration` |
| `System.Decimal`, `Decimal128` (on .NET 11) | `decimal` |
| `IReadOnlyList<X>` | `list(E')`, `E'` the expected type of `X` |
| `IReadOnlyDictionary<XK, XV>` | `map(K', V')` from `XK` and `XV` |
| `CelType` | `type` |
| `CelOptional<X>` | `optional_type(E')`, `E'` the expected type of `X`; `CelOptional<CelValue>` and `CelOptional<object>` give `optional_type(dyn)` |
| `Nullable<X>` | the wrapper of the CEL type of `X`: `int?` and `long?` give `wrapper(int)`; `uint?` and `ulong?` give `wrapper(uint)`; `double?`, `bool?` and `ReadOnlyMemory<byte>?` give `wrapper(double)`, `wrapper(bool)` and `wrapper(bytes)`; `DateTimeOffset?`, `CelTimestamp?`, `TimeSpan?` and `CelDuration?` give `timestamp` and `duration`, and `Decimal128?` and `decimal?` give `decimal`, which have no wrapper |
| a class, record, structure or interface of the application | its object type when a type source describes exactly this .NET type; otherwise `dyn`, and the instance is tested at the evaluation. An explicit `ExpectedType` must then be `dyn` or an object type |
| `CelValue`, `object` | `dyn`: a result of any type |
| `CelList` | `list(dyn)` |
| `CelMap` | `map(dyn, dyn)` |
