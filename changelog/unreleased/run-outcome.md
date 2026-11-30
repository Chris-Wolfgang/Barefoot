type: internal

`Business` has the rule for how a finished run ended (`RunOutcome`): Complete when every lookup is done, Failed when none is, Incomplete otherwise, for the run and for each search in it. A lookup the site does not offer counts as done. No service uses it yet.
