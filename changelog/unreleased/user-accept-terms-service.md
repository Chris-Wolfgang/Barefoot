type: feature

`Business` records that a person accepted the terms of use (`UserAccounts.AcceptDisclaimerAsync`). Accepting the version already accepted changes nothing: the store keeps the first instant. A version other than the one in force is `422 user.terms_version_not_current`. No host calls it yet.
