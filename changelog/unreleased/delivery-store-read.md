type: internal

`Data` reads one stored digest whole (`IDeliveryStore.ReadAsync`): where the delivery stands and the bodies that were or will be mailed. The read carries the caller's visibility: a digest belongs to the owner of its search, and a delivery the caller may not see reads as not there. The in-memory delivery store follows. No service uses it yet.
