// Tells the server that the person uses this page (IdleSignOut, SessionActivity), at most once per interval.
// The server decides when a session ends; a request, unlike the page's connection, also renews its cookie.
const address = new URL("authentication/activity", document.baseURI);

// What a person does. Not "scroll": a page also scrolls by itself, and a person scrolls with one of these.
const uses = ["pointerdown", "pointermove", "keydown", "click", "touchstart", "touchmove", "wheel"];

// How long after the idle lifetime the page checks for itself, so that the server, when it can, closes it first.
const grace = 5000;

let idle = 0;
let interval = 0;
let confirmedAt = 0;
let reportedAt = 0;
let usedAt = 0;
let waiting;
let checking;
let pointer = "";

export function start(idleMilliseconds, intervalMilliseconds) {
    const started = idle > 0;
    idle = idleMilliseconds;
    interval = intervalMilliseconds;
    if (started) {
        return;
    }

    confirmedAt = Date.now();
    for (const use of uses) {
        document.addEventListener(use, onUse, { capture: true, passive: true });
    }

    document.addEventListener("visibilitychange", check);
    check();
}

export async function report() {
    reportedAt = Date.now();
    if (await send("POST") === 204) {
        confirmedAt = Date.now();
    }
}

// Makes the warning a modal dialog: the browser moves the focus into it and gives it back when it closes.
// Escape is a key press, so it keeps the session, and the server takes the warning away once it knows.
export function open(dialog) {
    dialog.addEventListener("cancel", event => event.preventDefault());

    // It comes open but not modal, and showModal refuses a dialog that is open.
    dialog.removeAttribute("open");
    dialog.showModal();
}

export function close(dialog) {
    dialog.close();
}

function onUse(event) {
    if (!event.isTrusted || !hasMoved(event)) {
        return;
    }

    usedAt = Date.now();
    if (waiting !== undefined) {
        return;
    }

    // The last use within an interval is reported at its end, unless the computer slept until long after it.
    waiting = setTimeout(() => { // DevSkim: ignore DS172411 - the argument is a function, not a string to evaluate
        waiting = undefined;
        if (Date.now() - usedAt <= 2 * interval) {
            report();
        }
    }, Math.min(interval, Math.max(0, reportedAt + interval - Date.now())));
}

// A browser also sends a move when the page changes under a pointer that is still.
function hasMoved(event) {
    if (event.type !== "pointermove") {
        return true;
    }

    const before = pointer;
    pointer = `${event.screenX},${event.screenY}`;
    return before !== "" && before !== pointer;
}

// Once this page has had no use for the idle lifetime, it asks whether the session goes on, which adds nothing to
// it. If not, or if nobody answers, nothing stays on the screen: loading the page again leads to the sign-in page.
// The server has usually done so already, but not when the connection was lost, as while the computer slept.
async function check() {
    clearTimeout(checking);
    let left = confirmedAt + idle + grace - Date.now();
    if (left <= 0) {
        if (await send("HEAD") !== 204) {
            location.reload();
            return;
        }

        // Another page of the session is in use.
        left = interval;
    }

    clearTimeout(checking);
    checking = setTimeout(check, left);
}

// With this header a session that is over is answered with 401, not with a redirect.
async function send(method) {
    try {
        const answer = await fetch(address, { method, redirect: "manual", headers: { "X-Requested-With": "XMLHttpRequest" } });
        return answer.status;
    } catch {
        return undefined;
    }
}
