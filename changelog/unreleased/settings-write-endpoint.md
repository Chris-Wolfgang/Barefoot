type: feature

`PUT /api/v0/settings/{key}` lets an Admin change a setting without a deploy: `If-Match` names the version read (`428` without it, `412` when stale), a value outside its limits is `422 setting.value_invalid`, and the API instance that made the change reads it at once.
