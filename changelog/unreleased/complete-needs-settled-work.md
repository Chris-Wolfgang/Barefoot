type: fix

`complete` is refused with `run.search_not_settled` (409) while lookups of the search still wait in the run. Before, it made the digest from whatever had been found so far, and because a digest is made once, the search kept that partial digest for good.
