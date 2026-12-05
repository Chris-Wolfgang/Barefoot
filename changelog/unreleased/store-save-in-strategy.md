type: fix

Every store saves inside the database's retrying execution strategy, in a transaction opened there. Before, a store that changed an audited row on SQL Server would have been refused by the audit trail, which does not open a transaction outside the strategy; the SQLite tests could not see it. A save whose commit fails is reported as failed and never as a save that stored nothing.
