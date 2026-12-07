type: feature

`Data` counts an owner's Active searches, puts a search into a status when it is still at the version read, and deletes a Draft that never ran with the rows it names (`SearchStore`). A search that is not a Draft, or one a run took, also between the check and the delete, is refused. No service calls it yet.
