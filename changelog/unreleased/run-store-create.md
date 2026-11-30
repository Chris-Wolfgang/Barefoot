type: internal

The run store creates a run (`IRunStore.CreateAsync`): the run in progress, one part per search, every lookup and flight set waiting, and the links between them, in one save. A run it names that was left in progress is closed as incomplete in the same save. No service uses it yet.
