type: feature

The API answers `GET /catalog/status`, `GET /airports` and `GET /resorts` for any signed-in person who may read: when the reference data was last refreshed, and the airports and resorts a page at a time, narrowed by `find`. Only a caller who may change the reference data is told how many searches use each row.
