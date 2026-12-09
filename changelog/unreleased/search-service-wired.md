type: feature

SearchService implements ISearchService over SearchBook and SearchLifecycle, seeing what the caller's roles let them see; a search created without a named owner belongs to the signed-in person.
