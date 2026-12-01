type: fix

A digest is dated by the day its run started in the time zone its owner has chosen (`DigestDate`), not by the UTC day. An owner without a time zone still gets the UTC day.
