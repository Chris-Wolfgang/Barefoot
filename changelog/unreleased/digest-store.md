type: internal

`Core` has the port of the digest store (`IDigestStore`) and `Data` implements it (`DigestStore`): it stores a search's digest for a run as one waiting delivery per address and moves the search to Aggregated in the same step. A search that already has a digest keeps it. No service uses it yet.
