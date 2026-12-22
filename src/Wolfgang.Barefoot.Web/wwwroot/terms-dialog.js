// Makes the terms (TermsDialog) a modal dialog: the browser moves the focus to its title, keeps it inside
// and makes the rest of the page inert. Nothing but its own two buttons closes it.
export function open(dialog) {
    dialog.addEventListener("cancel", event => event.preventDefault());
    dialog.addEventListener("keydown", event => {
        if (event.key === "Escape") {
            event.preventDefault();
        }
    });

    // It comes open but not modal, and showModal refuses a dialog that is open.
    dialog.removeAttribute("open");
    dialog.showModal();
}

// Moves the focus, which left with the dialog, to the heading of the page that took its place.
export function focusPage() {
    const heading = document.querySelector("h1");
    if (heading) {
        heading.tabIndex = -1;
        heading.focus();
    }
}
