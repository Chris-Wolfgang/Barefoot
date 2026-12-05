type: internal

The test kit's `InMemoryDeliveryStore` reads the digests that wait oldest first (built, then address, then id) and cuts an error at 2000 characters, as the real delivery store does.
