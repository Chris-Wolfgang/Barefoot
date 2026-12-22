type: internal

Pacing, retries and the breaker happen once, in bf-scraper's run loop with the values the run hands it: Obe's BookingSite does one attempt per lookup, implements the run loop's ILookupSite, and a tripped run is aborted with the kind of trouble the last failure met.
