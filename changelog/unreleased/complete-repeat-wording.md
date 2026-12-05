type: fix

The description of `complete` no longer says that a repeat gives the same answer. The answer follows the lookups, so after a resume it can differ from the first, while the digest that was stored stays as it was. Nothing in the behaviour changes.
