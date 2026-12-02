type: internal

`Data` reads the digests of a run that wait to be sent (`DeliveryStore.ReadPendingAsync` behind the new `IDeliveryStore` port), oldest first. A digest that was sent, or whose sending failed, is not among them. No service uses it yet.
