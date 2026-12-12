type: feature

An Admin can set a resort's short name and drive time with `PUT /api/v0/resorts/{id}`, at the version `If-Match` names. The resort's other facts come from the booking site and stay read-only. A resort that does not exist answers 404 (`resort.not_found`), and a stale version answers 412.
