type: feature

`ReferenceDataClient`, exposed as `ApiClient.ReferenceData`, implements `IReferenceDataService` over HTTP: `getCatalogStatus`, `listResorts`, `updateResort` and `setAirportTimeZone` (both with `If-Match`), and `listAirports`. `ListVocabularyAsync` fails with `NotSupportedException` until `listVocabulary` serves a page.
