type: feature

`GET /api/v0/flight-sets/{flightSetId}/options` pages the round trips of one departure airport's flight set, the cheapest first. Each comes with its flights each way, the stops, the time each way takes (when both end airports have a time zone) and the wait between flights. A request without `size` gets the new setting `results.flight_options_page_size` (default 10, 1 to 50). A flight set the caller does not see is `404 result.flight_set_not_found`.
