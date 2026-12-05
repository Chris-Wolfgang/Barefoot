type: fix

Two `complete` calls for the same search that race each other store its digest once. Before, both could read the earlier stage and both store one delivery per address, so every recipient was mailed twice. The move to "aggregated" is now one statement that changes the row only while it is not yet aggregated, in the same transaction as the deliveries.
