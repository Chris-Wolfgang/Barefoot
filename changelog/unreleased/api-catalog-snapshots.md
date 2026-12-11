type: feature

Add `POST /catalog/airports` and `POST /catalog/resorts`. A caller with the write-catalog-snapshots permission (the scraper) sends a snapshot of what the booking site shows; the API adds, updates and deactivates entries to match and answers the counts and any warnings. A snapshot the safety rule refuses changes nothing and is `422 catalog.snapshot_refused`.
