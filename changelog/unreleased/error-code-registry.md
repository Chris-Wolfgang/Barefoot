type: internal

`Core` lists every error code it defines in one place (`ErrorCodes.All`, `ErrorCodes.Named`). A code is on the list by being a public static field of a public static class; two codes with one name stop the program when the list is first read.
