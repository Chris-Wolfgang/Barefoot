type: feature

`Business` checks the two values an Admin gives a resort before they are stored (`ResortEntry`): a short name of at most 200 characters, trimmed, and a drive time that is not negative. What is wrong is one of three new error codes, `resort.short_name_required`, `resort.short_name_too_long` and `resort.drive_minutes_negative`. No host calls it yet.
