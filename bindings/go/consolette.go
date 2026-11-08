package consolette

/*
#include <stdlib.h>
#include "consolette.h"
*/
import "C"

import (
	"errors"
	"unsafe"
)

// Init initializes the Consolette library.
func Init() error {
	result := C.Consolette_Init()
	if result != 0 {
		return errors.New(C.GoString(C.Consolette_GetLastError()))
	}
	return nil
}

// Shutdown shuts down the Consolette library.
func Shutdown() {
	C.Consolette_Shutdown()
}

// GetLastError returns the last error message.
func GetLastError() string {
	ptr := C.Consolette_GetLastError()
	if ptr == nil {
		return ""
	}
	return C.GoString(ptr)
}

// Free frees a string allocated by Consolette.
func Free(s string) {
	cstr := C.CString(s)
	defer C.free(unsafe.Pointer(cstr))
	C.Consolette_Free(cstr)
}

// Placeholder for future API functions:
// - CreateTable
// - CreateTree
// - CreateProgressBar
// - CreateInputBox
// - etc.