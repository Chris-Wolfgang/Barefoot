type: feature

`ReferenceDataClient`, exposed as `ApiClient.ReferenceData`, implements `IReferenceDataService` over HTTP: `getCatalogStatus`, `listResorts`, `updateResort` (`If-Match`) and `listAirports`. `SetAirportTimeZoneAsync` fails with `NotSupportedException` until the API has `setAirportTimeZone`, and `ListVocabularyAsync` does too until `listVocabulary` serves a page.
