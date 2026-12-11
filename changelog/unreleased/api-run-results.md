type: feature

Add `POST /runs/{id}/requests/{requestId}/result` and `POST /runs/{id}/flight-sets/{flightSetId}/result`: a worker with the execute-runs permission reports what a claimed lookup found and gets `204`. The same body again for the attempt changes nothing; a different body is `422` and a superseded or expired attempt `409`.
