type: fix

`Data` forgets a search it read to change when it refuses the change (an old version, an unknown choice, a name the owner has, or a search that cannot be deleted), so a later write on the same context reads the search as stored now and is not answered as stale.
