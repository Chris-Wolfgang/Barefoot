type: internal

A worker can report the result of a room lookup (`RunResults.ReportRoomsAsync` in `Business`, `RunStore.StoreRoomsAsync` in `Data`): the rooms are stored with their room categories and the vocabulary values they name, and the lookup is settled as succeeded, failed or not available. The same result again changes nothing; a different one for the attempt is `422 run.result_conflict`; a late one is `409 run.attempt_superseded`. No endpoint calls it yet.
