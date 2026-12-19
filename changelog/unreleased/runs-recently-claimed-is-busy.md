type: fix

A new run or a resume is refused while the last run was claimed within one lease length, so a run between a stored result and its next claim is no longer closed as incomplete or re-queued under its worker.
