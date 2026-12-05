type: fix

A resort whose gateway airport is not in the airport catalog is no longer counted as updated, rewritten and audited on every catalog refresh. Such a gateway is stored as none, and the snapshot is now compared the same way; the resort is updated once, when the airport is there.
