type: fix

The time of the last catalog refresh and the run a digest is compared with are now found by the database, which reads one row. Before, every refresh row and every run a search took part in were loaded and compared in memory, because of a comment that said SQLite could not compare instants; it can, since every instant is stored in a form the database orders.
