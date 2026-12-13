type: internal

`ApiClient.Settings` implements `ISettingService` over HTTP: list, get, set and reset a setting, each signed in; a change sends its version as `If-Match`, and the key is escaped in the route.
