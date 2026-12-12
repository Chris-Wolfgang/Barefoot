type: internal

Contract tests for the issues client: list, acknowledge one and acknowledge all through the real `ApiClient` to the real host, plus the 404 for an unknown issue. `ContractHost.ChangeDatabaseAsync` writes rows that no API operation writes.
