type: fix

When a new run start closes an earlier run that was left in progress (a crashed worker), that run now ends as `Failed`, in the same save as the new start: each of its searches gets the outcome its work earned instead of staying "in progress" for good, every lease in it is given back, and it ends at its last claim instead of at the new start, so the time it stood idle no longer counts as work. `Incomplete` is kept for a run that can still be resumed.
