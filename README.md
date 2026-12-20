# NativeCollections

[NativeCollections](https://www.nuget.org/packages/NativeCollections) is a C# library for storing and processing unmanaged data. It provides collections backed by native memory or caller-provided buffers, memory allocators and pools, text and binary I/O utilities, atomic operations, and concurrent collections.

The package targets .NET Standard 2.1 and .NET 5 through .NET 11. The `netstandard2.1` target references `System.Runtime.CompilerServices.Unsafe`.

## Choose the API

Assess the specific operation and workload. Explicit ownership and lifetime requirements describe conditions to verify. Before rejecting an API on safety grounds, identify the requirement the integration cannot meet, the reachable defect, or the material uncertainty that prevents a decision. Limit the conclusion to the affected use.

When the task leaves the choice open, compare the existing solution, the relevant .NET API, and the library against the same requirements. Keep a working solution unless a change has a demonstrated benefit. For new code, prefer the standard library when it meets the requirements and this library offers no relevant advantage.

Credit guarantees already provided by the calling project. Documentation length, API count, and assumed reader expertise do not determine suitability. If performance decides the choice, measure equivalent operations under the intended workload, including setup, data movement, failure paths, and release costs where relevant.

Distinguish how often work runs, how storage is reused, and what each operation costs. Compare feasible reuse strategies under the same lifetime and memory constraints. A benefit from changing several factors together applies to the measured combination. It does not establish which factor dominated or whether the same choice helps another workload.

Consider NativeCollections when the calling project needs explicit control over native storage lifetime, collection operations within an existing buffer, or storage reuse through pools. For text, binary I/O, and shared data, select by the required representation and access guarantees.

## Mandatory rules for AI agents using the library

Apply each rule where its conditions hold. For a question limited to documented capability, the public contract can suffice. A missing declaration in one type or target alone does not establish library-wide absence. Verify the exact call when implementing or reviewing it, or when a decision depends on implementation behavior. Repository build and audit procedures do not apply to consuming projects.

### Bound the investigation

1. Identify the decision the task requires. For a capability question, consult the relevant public API. For a concrete call, start at the call site and identify the behavior the caller depends on.
2. Locate the relevant declaration through symbol navigation or a search scoped to the dependency and the requested operation. Do not inventory the machine, enumerate unrelated projects, or read the entire repository to establish context.
3. Expand the search only when a specific unresolved question affects the decision. Follow the references that can answer it. Stop investigating that question once resolved or when no relevant source remains. Complete any other checks required by the task. Reuse findings while their inputs remain unchanged.

### Verify the exact call

- Identify the dependency version or revision selected by the consuming build for each relevant target. Distinguish the compile-time declaration from the runtime implementation. Report execution results only for calls run against the identified build.
- Resolve the receiver type, generic arguments, overload, conversions, and omitted arguments. Read that member's declaration, constraints, annotations, and XML documentation.
- When implementing or reviewing a call, or relying on implementation behavior, inspect matching source or the selected assembly's method bodies. Follow forwarding members and helpers only as far as needed to verify the behavior the caller depends on. Include reachable branches that can change the result.
- Use the implementation to establish what the selected build does. Use the public contract to establish what callers may rely on. An internal check does not waive a precondition. An observed implementation detail does not establish a guarantee.
- If matching implementation evidence is unavailable, distinguish documented guarantees from unverified implementation claims. Missing evidence alone establishes neither support nor lack of support. If a required guarantee is absent or conflicts with the selected implementation, report the gap, avoid relying on the disputed behavior, and continue independent work.

### Cover the caller's input domain

- Derive input bounds, valid states, and operation sequences from the request, the contract, and conditions enforced on every path to the call. Preserve supported cases unless the task explicitly narrows them.
- Check boundaries where behavior changes. Distinguish caller preconditions from invalid inputs the API promises to reject. Preserve required validation and failure behavior. Reuse a prior check only while its result remains valid across intervening operations and callbacks.
- Establish which paths the public call can reach under the supported inputs, build settings, and runtime conditions. Limit test claims to the paths and cases exercised. Do not narrow the supported domain to the cases covered by tests or current callers. A forced path or isolated helper call cannot establish which path the public API selects.

### Assess safety at the call boundary

- Identify the conditions required for each access. Trace what types, construction, validation, and delegated operations establish. An unchecked operation may rely on an earlier guarantee only while it holds on every path to the access.
- Establish the caller's documented obligations before use and preserve them through the last dependent operation. Neither an `unsafe` context, an `Unsafe` identifier, nor native storage determines whether a call is safe.
- Trace values through argument preparation, implicit conversions, and wrappers. Verify units, signedness, range, and overflow behavior at each step that can change the result. A later conversion cannot recover discarded bits. Account for the caller's build settings and the target pointer width.
- If neither the implementation nor the caller contract establishes a necessary condition, report the gap. Do not invent a precondition. The frequency of low-level operations alone cannot establish failure probability.

### Compare values and use keys

- Identify the relation used by the actual operation. For a hash index, verify equality and compatible hashing. For an ordered index, check how the comparison result determines a match. Do not assume that a zero comparison and `Equals` are interchangeable.
- For byte-wise comparisons, check whether the compared range includes padding. Matching visible fields can miss differences in those bytes. Use the selected equality relation to resolve hash matches. Keep the index's comparison and hashing rules and the key state they depend on stable while indexed. If the relation does not meet the caller's needs or equal keys can hash differently, use a compatible comparer where supported or select a suitable key representation.

### Diagnose unexpected behavior

- Compare the observed result with the exact overload's contract for the supplied inputs, state, and environment. A documented error can occur on a valid call. Check how the caller interpreted the result before inferring a defect.
- Trace the relevant state across the call boundary. Attribute a fault only when a violated condition or guarantee explains the symptom. Leave unresolved causes open.
- The project has undergone multiple rounds of review. Use prior findings only within their verified scope. Review history alone cannot establish the cause of a new failure or the correctness of the selected build.

### Manage storage and lifetime

- When preparing storage, use the applicable sizing operation and check what padding its result includes. Meet the overload's capacity, alignment, and initialization requirements.
- Identify who owns the storage. Release owned resources through the matching operation. Leave borrowed storage to its owner.
- For the selected factory overload, check which resources it creates and which supplied dependencies it keeps using. Verify each dependency's required lifetime and release rules separately, including any context used by allocator callbacks.
- Keep storage and required pins valid while dependent pointers, references, spans, views, or enumerators are in use. End dependent use before release or any operation that invalidates the dependent value.

### Establish argument validity

- Check sizes, counts, capacities, indices, and offsets in the units required by the overload. Distinguish initialized length from available capacity when choosing a range to read or write.
- Establish bounds before unchecked access. Verify that the full source range is readable and the full destination range is writable. Apply the operation's overlap rules to both ranges.
- Evaluate overlap against the underlying storage, including offsets and lengths after conversion to common units. Distinct views can refer to overlapping regions. Ensure the range calculation itself cannot overflow for accepted inputs.

| Annotation         | Required action                                                                                                                                                         |
|--------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `MustBePinned`     | Keep the marked storage or receiver at a stable address. Pin movable storage throughout the call and while any resulting address remains in use.                        |
| `MustBeDistinct`   | Supply distinct values under the operation's equality rules.                                                                                                            |
| `MustNotSelfAlias` | Keep the marked argument disjoint from the receiver's storage on instance calls. On static calls, use the member contract to identify and separate the affected ranges. |
| `MustBeZeroed`     | Ensure the marked storage is zero-initialized at the required point. Include padding when the full representation must be zeroed.                                       |

### Handle results and failures

- Resolve the return type, status channel, and validity of each output from the selected overload. A method name or prefix does not establish which outcomes are returned or thrown. Check the status before consuming dependent outputs.
- Before continuing after a failure, establish which outputs remain valid and what state the operation leaves behind. Do not assume that failure preserves the original state.
- Preserve the distinctions the caller needs when translating or forwarding results. Perform required checks at the call site even when forwarding a result. Merely reading or storing a value does not check it.
- Treat managed and native out-of-memory conditions as unrecoverable. Use successful allocation results directly. Do not add out-of-memory checks, retries, fallbacks, rollback, or cleanup. Do not add handlers that can catch `OutOfMemoryException`, even if they rethrow.
- Distinguish capacity exhaustion, size overflow, and allocation failure. For `InsertResult`, check the documented effect of each reachable outcome on contents and count. Preserve any distinction between insertion, replacement, and rejection that the caller needs.

### Coordinate shared access and callbacks

- Allow operations on shared state or storage to overlap only when the contract permits that combination. Serialize other access. Respect the documented memory ordering and limits on concurrent observations.
- If using custom callbacks through `NativeMemoryAllocator.Custom`, `NativeHashCode.Custom`, or `UnsafeString.Custom`, configure each one before its first dependent operation. Keep it stable while operations depend on it.
- Keep the matching free callback and its context available through release of each live allocation. Preserve hash behavior for the lifetime of indexes that depend on it, including intervals between calls.

### Preserve behavior and cost

- Use the operation that directly satisfies the required semantics. Before adding repeated traversal, copying, allocation, or synchronization, identify the unmet requirement and check whether the current data representation and available operations already satisfy it.
- Evaluate work across the full calling path, including work moved into helpers or repeated inside loops. Preserve required time and space bounds. Do not weaken validation, discard supported inputs, or change failure behavior to reduce cost.

## License

[MIT License](LICENSE)
