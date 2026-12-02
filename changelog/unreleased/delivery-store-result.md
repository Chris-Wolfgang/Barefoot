type: internal

`Data` records how sending a stored digest went (`DeliveryStore.RecordSentAsync` and `RecordFailedAsync`): sent or failed, one more attempt, and the error. When every digest of a search in a run is sent, the search moves to Emailed. A digest that was sent before stays sent when a later attempt fails. No service uses it yet.
