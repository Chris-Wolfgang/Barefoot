type: internal

`Data` can name the signed-in person on an audit row (`CallerAuditUserProvider`): `user_id` is the application that called and `on_behalf_of` is the person, when one is signed in. Who that is comes from a new port, `ICaller`, which a host implements. No host uses it yet.
