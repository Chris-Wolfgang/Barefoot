type: fix

A site lookup that runs out of time now reports its time limit with a decimal point (Waited 1.5 s for the room list.) on every machine; a machine whose culture uses a decimal comma used to write 1,5.
