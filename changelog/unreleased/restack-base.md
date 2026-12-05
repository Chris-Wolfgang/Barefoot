type: internal

`scripts/restack.ps1` no longer assumes `main`: without `-Base` it reads the base from the bottom pull request, and the documented command passes `-Base develop`.
