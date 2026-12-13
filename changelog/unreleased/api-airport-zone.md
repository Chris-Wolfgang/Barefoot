type: feature

An Admin can set an airport's time zone with `PUT /api/v0/airports/{id}/time-zone`, at the version `If-Match` names. The zone must be an IANA id. Setting it resolves the Open issue that says the airport has no zone. An airport that does not exist answers 404 (`airport.not_found`), and a stale version answers 412.
