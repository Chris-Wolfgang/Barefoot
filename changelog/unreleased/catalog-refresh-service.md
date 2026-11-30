type: internal

`Business` has the service that refreshes the catalog from a snapshot (`CatalogService`), over a store interface in `Core` (`ICatalogStore`). A refused snapshot is recorded and reported with the error code `catalog.snapshot_refused` (`ErrorCodeException`). No store for the database exists yet, and no host uses the service.
