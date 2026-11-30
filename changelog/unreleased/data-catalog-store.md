type: internal

`Data` has the store of the catalog refresh (`CatalogStore`): it reads the airports and the resorts, and applies the changes of a snapshot together with its `catalog_refresh` row. A resort that goes offline or comes back gets a new `resort_span`. A resort gateway code is now compared in its stored form. No host uses the store yet.
