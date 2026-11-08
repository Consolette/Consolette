"""Consolette Python bindings."""

import ctypes
import ctypes.util
from pathlib import Path

# Load the shared library
_lib_path = Path(__file__).parent / "libConsolette.dylib"
if not _lib_path.exists():
    # Try system paths
    _lib_path = ctypes.util.find_library("Consolette")
    if _lib_path is None:
        raise OSError("Could not find libConsolette shared library")

_lib = ctypes.CDLL(str(_lib_path))

# Define function signatures
_lib.Consolette_Init.restype = ctypes.c_int
_lib.Consolette_Init.argtypes = []

_lib.Consolette_Shutdown.restype = None
_lib.Consolette_Shutdown.argtypes = []

_lib.Consolette_GetLastError.restype = ctypes.c_char_p
_lib.Consolette_GetLastError.argtypes = []

_lib.Consolette_Free.restype = None
_lib.Consolette_Free.argtypes = [ctypes.c_char_p]


def init():
    """Initialize the Consolette library."""
    result = _lib.Consolette_Init()
    if result != 0:
        error = get_last_error()
        raise RuntimeError(f"Consolette_Init failed: {error}")


def shutdown():
    """Shutdown the Consolette library."""
    _lib.Consolette_Shutdown()


def get_last_error():
    """Get the last error message."""
    error_bytes = _lib.Consolette_GetLastError()
    if error_bytes is None:
        return ""
    return error_bytes.decode("utf-8")


# Placeholder for future API functions:
# - create_table
# - create_tree
# - create_progress_bar
# - create_input_box
# - etc.