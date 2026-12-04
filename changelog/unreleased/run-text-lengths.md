type: fix

The reason a run was aborted for, what started a run and the name a worker gives itself are cut to the length that is stored (500, 200 and 200 characters). Before, a longer text would have failed when stored, and a run could not have been aborted with a long reason.
