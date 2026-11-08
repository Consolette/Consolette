#ifndef CONSOLETTE_H
#define CONSOLETTE_H

#ifdef __cplusplus
extern "C" {
#endif

/**
 * Initialize the Consolette library. Must be called before any other function.
 * Returns 0 on success, non-zero on error.
 */
int Consolette_Init(void);

/**
 * Shutdown the Consolette library and free resources.
 * Must be called before the application exits.
 */
void Consolette_Shutdown(void);

/**
 * Get the last error message. Returns a UTF-8 string owned by the library.
 * The string is valid until the next Consolette call.
 */
const char* Consolette_GetLastError(void);

/**
 * Free a string allocated by Consolette.
 */
void Consolette_Free(char* str);

// Placeholder for future API functions:
// - Consolette_CreateTable
// - Consolette_CreateTree
// - Consolette_CreateProgressBar
// - Consolette_CreateInputBox
// - etc.

#ifdef __cplusplus
}
#endif

#endif // CONSOLETTE_H