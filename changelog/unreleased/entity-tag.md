type: feature

`Core` writes and reads the ETag of a row (`EntityTag`): the row's `Version` in quotes, strong, `"0"` for a row never saved. Anything that is not one such tag (`*`, a weak tag, a list, quotes around something else) reads as no version.
