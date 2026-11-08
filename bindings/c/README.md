# C Bindings for Consolette

This directory contains the C interface and header file for using Consolette from C applications.

## Building

The library is built as a Native AOT shared library. From the repository root:

```bash
dotnet publish src/Consolette -c Release -r osx-arm64 -p:PublishAot=true
```

This produces `libConsolette.dylib` (macOS), `libConsolette.so` (Linux), or `Consolette.dll` (Windows).

## Usage

Include the header:

```c
#include "consolette.h"
```

Link against the shared library and initialize before use:

```c
Consolette_Init();
// ... use the library ...
Consolette_Shutdown();
```

## Memory Management

All strings returned by Consolette are UTF-8 encoded and owned by the caller. Free them with `Consolette_Free()`.

## Error Handling

Functions return an error code (0 for success, non-zero for errors). Use `Consolette_GetLastError()` to retrieve a human-readable error message.