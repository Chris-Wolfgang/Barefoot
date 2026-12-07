type: feature

`Business` decides what a search definition must look like before it is stored (`SearchEntry`): a Draft may leave out its brand, resorts, nights, adults, check-in window, cabin or departure airports, a search that runs or has run may not, and a wrong value is refused in every status with its `search.*` code. Without flights the cabin, airports, longest flight and most stops are dropped. `ErrorCodeException.Of` turns a validation failure into the refusal the API answers with.
