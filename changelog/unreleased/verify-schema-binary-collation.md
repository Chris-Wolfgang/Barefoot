type: fix

`bf-maint verify-schema` reports a case-sensitive column that has lost its `Latin1_General_100_BIN2` collation, as an `ALTER COLUMN` without `COLLATE` leaves it, instead of finding no difference.
