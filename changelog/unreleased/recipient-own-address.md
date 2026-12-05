type: fix

An address book no longer accepts the address its owner signs in with (`recipient.own_address`, 422). A digest always goes to that address, so the entry used one of the owner's recipient places and was then dropped when the digest was mailed.
