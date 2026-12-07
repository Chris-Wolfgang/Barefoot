type: feature

`Business` checks the time zone an Admin gives an airport before it is stored (`AirportZone`): it must be the IANA name of a zone the application knows, such as `America/St_Vincent`; a Windows zone name is refused. What is wrong is one of two new error codes, `airport.time_zone_required` and `airport.time_zone_unknown`. No host calls it yet.
