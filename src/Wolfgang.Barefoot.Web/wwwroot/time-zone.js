// The browser's IANA time-zone name, such as "America/New_York", for the pages that show an instant
// in the viewer's own time (AllowanceUsedUp).
export function timeZone() {
    return Intl.DateTimeFormat().resolvedOptions().timeZone;
}
