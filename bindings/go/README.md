# Go Bindings for Consolette

This directory contains Go bindings for the Consolette library using cgo.

## Building

1. Build the Native AOT shared library:

```bash
dotnet publish src/Consolette -c Release -r <runtime> -p:PublishAot=true
```

2. Build the Go bindings:

```bash
go build -o consolette-example example/main.go
```

## Usage

```go
package main

import (
    "github.com/consolette/consolette-go"
)

func main() {
    consolette.Init()
    defer consolette.Shutdown()
    
    // ... use the library ...
}
```

## Memory Management

Strings returned by Consolette are automatically converted to Go strings.