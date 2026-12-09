type: internal

The test kit has `InMemorySearchStore`, a search store held in memory that keeps the rules of the real one: a name once per owner, a version that moves on with each change, only known rows named, no flight value without flights, and a delete only of a Draft that never ran.
