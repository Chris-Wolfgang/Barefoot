type: internal

`Business` puts a digest together from what was read for it (`DigestAssembly`): a section per resort with its room cards and how its cheapest total moved, the lines of what was searched, shown and completed, and a sentence for each resort that was offline. The links into the web UI come from a new port, `IDigestLinks`, which a host implements. No service uses it yet.
