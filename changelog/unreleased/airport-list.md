type: internal

`Data` lists the airports one page at a time (`ReferenceDataStore.ListAirportsAsync` behind the new `IReferenceDataStore` port): by keyset on the code, forwards and back, A to Z or Z to A, narrowed by text in the code or the name, and with the number of searches that depart from each airport when an Admin asks. No service uses it yet.
