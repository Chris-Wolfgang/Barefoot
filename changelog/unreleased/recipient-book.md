type: feature

`Business` keeps an owner's address book (`RecipientBook`): it lists the book and adds a recipient. An address the owner already has is `409 recipient.address_taken`; a full book is `422 recipient.limit_reached`, at the new setting `digest.max_recipients_per_owner` (5 by default). No host calls it yet.
