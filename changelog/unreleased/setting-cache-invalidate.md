type: fix

The instance that changes a setting sees its own change at once even when another request was reading the settings at that moment. Before, that read could put the old values back for up to 30 seconds. Requests that find the cached settings old at the same moment now ask the database once between them, not once each.
