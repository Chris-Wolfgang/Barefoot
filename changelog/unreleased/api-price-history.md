type: feature

`GET /searches/{searchId}/price-history/options` lists the rooms and check-in dates a search captured at one of its resorts, and `GET /searches/{searchId}/price-history` reads every capture of one room on one check-in date, oldest first, with its total and its change since the capture before. An Editor reads their own captures; an Admin may ask for every user's with `scope=AllUsers`.
