type: feature

`Business` completes a search for a run (`SearchCompletion`): it builds the search's digest from what the run found, renders it, and stores it with one delivery per recipient, waiting to be sent. A repeat gives the same answer and stores no second digest; a search the run left out gets none; a search that is not part of the run is `404 run.search_not_found`. No host calls it yet.
