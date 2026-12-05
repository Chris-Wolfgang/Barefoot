type: fix

`bf-maint` opens the database inside its retry budget, so a database that is resuming is waited for; before, the first "cannot open database" ended the run with exit code 8. A `--to` that matches no migration is refused with exit code 4 before the database is touched; before, a typing mistake against a database that was away waited out the retry budget and ended with exit code 8.
