type: feature

Add `POST /runs/{id}/searches/{searchId}/complete`. A worker with the execute-runs permission completes a search for a run: the API builds the search's digest and stores it, one delivery per recipient, to be sent later, and answers how the run went for the search. A repeat stores no second digest. Digest links start with the new `Barefoot:WebUiBaseUrl` bootstrap key, and the product name comes from `Barefoot:ProductName` ("Barefoot Vacation" when it is not set).
