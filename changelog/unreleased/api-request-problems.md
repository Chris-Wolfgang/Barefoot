type: feature

The API answers three more failures as problem details: `404 request.no_such_route` for an address no route answers at, `405 request.method_not_allowed` for a method the address does not take, and `400 request.malformed` for a request the host could not read. Before, the first two had no body and the third was a `500`.
