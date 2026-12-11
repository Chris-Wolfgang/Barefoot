type: feature

Add `DELETE /settings/{key}`. An Admin puts a setting back to its default by removing its stored value, if it is still at the version `If-Match` names; the answer is `204`. A missing or `*` tag is `428`, a stale one `412`.
