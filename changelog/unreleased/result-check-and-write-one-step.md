type: fix

A result is checked and stored in one step. Before, the attempt was checked on one read and the result written on another, so a retry racing the original could store the rooms or round trips twice, and a result checked just before its lease ran out could settle the next worker's attempt. The store now writes only while the row still says the attempt of the result and has no result, and the row's version makes the loser of a race store nothing; the loser is answered from what is stored.
