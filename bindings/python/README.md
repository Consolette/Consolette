# Python Bindings for Consolette

This directory contains Python bindings for the Consolette library using ctypes.

## Installation

1. Build the Native AOT shared library:

```bash
dotnet publish src/Consolette -c Release -r <runtime> -p:PublishAot=true
```

2. Copy the shared library to this directory or add it to your `LD_LIBRARY_PATH` / `DYLD_LIBRARY_PATH`.

3. Install the Python package:

```bash
pip install -e .
```

## Usage

```python
import consolette

consolette.init()
# ... use the library ...
consolette.shutdown()
```

## Memory Management

Strings returned by Consolette are automatically converted to Python strings and freed.