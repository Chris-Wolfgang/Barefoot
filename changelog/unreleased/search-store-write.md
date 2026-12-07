type: feature

`Data` stores a new search as a Draft and replaces the definition of one (`SearchStore`), with the resorts, departure airports, room filters and recipients it names. A name the owner already has, once trimmed and with case ignored, is refused, also when two saves race; a change names the version it was read at; a resort, airport or room value that does not exist, a room value of another kind than its list, or a recipient outside the owner's address book is refused with the field that names it. Without flights, no flight value is stored. No service calls it yet.
