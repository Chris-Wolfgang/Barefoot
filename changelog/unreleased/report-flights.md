type: internal

A worker can report the result of a flight-set lookup (`RunResults.ReportFlightsAsync` in `Business`, `RunStore.StoreFlightsAsync` in `Data`), under the same attempt-token rules as a room lookup: each round trip is stored with its way out, its way back and their legs in order, and the flight set is settled as succeeded, failed or not available. No endpoint calls it yet.
