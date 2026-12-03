type: internal

Fuzz tests (`Wolfgang.Barefoot.Tests.Fuzz`, CsCheck): generated message templates must either be refused when an error code is constructed or write a message, and every setting value must read back from its stored text. Each property runs 1000 cases in a test run; `FUZZ_ITER` raises the count.
