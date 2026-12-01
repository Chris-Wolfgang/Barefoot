type: internal

`Data` reads the discovered room vocabularies with the time each value was last seen, and the starts of the runs that read results (`VocabularyStore` behind the new `IVocabularyStore` port). A run that failed outright is left out. No service uses it yet.
