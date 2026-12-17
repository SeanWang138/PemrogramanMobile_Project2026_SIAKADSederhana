window.siakad = (() => {
    const isOutside = (e, dialog) => {
        const r = dialog.getBoundingClientRect();
        return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    };

    const attachBackdropFallback = (dialog) => {
        if (dialog.dataset.siakadBackdrop === "1" || "closedBy" in HTMLDialogElement.prototype) {
            return;
        }
        dialog.dataset.siakadBackdrop = "1";
        let pressedOutside = false;
        dialog.addEventListener("pointerdown", (e) => {
            if (dialog.getAttribute("closedby") === "any") {
                pressedOutside = isOutside(e, dialog);
            }
        });
        dialog.addEventListener("pointerup", (e) => {
            if (pressedOutside && dialog.getAttribute("closedby") === "any" && isOutside(e, dialog)) {
                dialog.close("backdrop");
            }
            pressedOutside = false;
        });
    };

    return {
        showModal(dialog) {
            if (!dialog || typeof dialog.showModal !== "function") return;
            attachBackdropFallback(dialog);
            if (!dialog.open) {
                dialog.showModal();
            }
        },
        closeModal(dialog) {
            if (!dialog || typeof dialog.close !== "function") return;
            if (dialog.open) {
                dialog.returnValue = "";
                dialog.close();
            }
        },
        syncPopover(el, visible) {
            if (!el || typeof el.showPopover !== "function") return;
            try {
                const isOpen = el.matches(":popover-open");
                if (visible && !isOpen) el.showPopover();
                if (!visible && isOpen) el.hidePopover();
            } catch {
                // Abaikan bila elemen sedang dilepas dari DOM.
            }
        }
    };
})();
