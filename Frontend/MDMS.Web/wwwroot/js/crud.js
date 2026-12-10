// Customer and meter create / edit / (de)activate / bulk deactivate.
// The browser only talks to this site's /ajax endpoints; the Backend JWT
// stays in the server-side session.
(function () {
    const csrf =
        document.querySelector('meta[name="csrf-token"]')?.content ?? "";

    const PREVIEW_NOTE =
        "This is a preview action. No database records will be modified.";

    // The action the shared confirmation dialog will run: { method, url, body }
    let pending = null;

    async function send(method, url, body) {
        try {
            const res = await fetch(url, {
                method,
                credentials: "same-origin",
                headers: {
                    "Content-Type": "application/json",
                    RequestVerificationToken: csrf
                },
                body: body ? JSON.stringify(body) : undefined
            });

            if (res.redirected) {
                location.href = res.url; // session expired -> login
                return { ok: false, message: "Session expired." };
            }

            let data = {};
            try { data = await res.json(); } catch { /* no body */ }

            return {
                ok: res.ok,
                data,
                message: data.message ||
                    (res.ok ? "Done." : "The request failed.")
            };
        } catch {
            return { ok: false, message: "Unable to reach the server." };
        }
    }

    async function getJson(url, signal) {
        try {
            const res = await fetch(url, {
                credentials: "same-origin",
                headers: { Accept: "application/json" },
                signal
            });

            return res.ok && !res.redirected ? await res.json() : null;
        } catch {
            return null;
        }
    }

    // Keep the message across the reload that refreshes the list.
    function done(message) {
        sessionStorage.setItem("mdms-toast", message);
        location.reload();
    }

    document.addEventListener("DOMContentLoaded", () => {
        const message = sessionStorage.getItem("mdms-toast");

        if (message) {
            sessionStorage.removeItem("mdms-toast");
            showToast(message);
        }
    });

    // Runs the browser's own field checks, then sends. Disables the submit
    // button while saving so a double click cannot create two records.
    async function submitForm(event, method, url, bodyOf, onSaved) {
        event.preventDefault();

        const form = event.target;
        const error = form.querySelector(".dialog-error");
        const button = form.querySelector("button[type=submit]");

        error.textContent = "";

        if (!form.checkValidity()) {
            form.reportValidity();
            return;
        }

        button.disabled = true;
        const result = await send(method, url, bodyOf(form));
        button.disabled = false;

        if (result.ok) {
            form.closest("dialog").close();
            if (onSaved) onSaved(result);
            else done(result.message);
        } else {
            error.textContent = result.message;
        }
    }

    function openConfirmFor(title, message, note, action) {
        pending = action;

        document.getElementById("confirmTitle").textContent = title;
        document.getElementById("confirmMessage").textContent = message;
        document.getElementById("confirmNote").textContent = note;

        openDialog("confirmDialog");
    }

    // ---------------------------------------------------------- customers

    const customerBody = form => ({
        name: form.elements.fullName.value.trim(),
        email: form.elements.email.value.trim(),
        phone: form.elements.phone.value.trim()
    });

    window.openCustomerForMeter = function () {
        const form = document.querySelector("#addCustomer form");
        form.reset();
        form.querySelector(".dialog-error").textContent = "";
        openDialog("addCustomer");
    };

    window.submitAddCustomer = event => {
        const meter = document.getElementById("meterDialog");

        return submitForm(event, "POST", "/ajax/customers", customerBody,
            meter?.open ? result => {
                const customer = result.data;
                const select = meter.querySelector("#meterCustomer");
                select.options[0].textContent = "Select customer";
                select.add(option(customer.id, `${customer.name} (${customer.email})`));
                select.value = String(customer.id);
                select.focus();
                const status = meter.querySelector("#meterCustomerStatus");
                status.textContent = result.message;
                status.hidden = false;
            } : undefined);
    };

    window.submitEditCustomer = event =>
        submitForm(
            event,
            "PUT",
            `/ajax/customers/${event.target.elements.id.value}`,
            customerBody);

    window.openEditCustomer = function (button) {
        const form = document.querySelector("#editCustomer form");

        form.elements.id.value = button.dataset.id;
        form.elements.fullName.value = button.dataset.name || "";
        form.elements.email.value = button.dataset.email || "";
        form.elements.phone.value = button.dataset.phone || "";
        form.querySelector(".dialog-error").textContent = "";

        openDialog("editCustomer");
    };

    window.openStatusConfirm = function (button) {
        const action = button.dataset.action;
        const deactivate = action === "Deactivate";
        const meters = Number(button.dataset.meters || 0);

        openConfirmFor(
            `${action} Customer`,
            `Are you sure you want to ${action.toLowerCase()} ` +
                `${button.dataset.name}?`,
            deactivate
                ? `Their ${meters} meter(s) will also be deactivated, and ` +
                  "they will be signed out immediately."
                : "They can sign in again. Their meters stay deactivated " +
                  "until you re-activate them.",
            {
                method: "PATCH",
                url: `/ajax/customers/${button.dataset.id}/status`,
                body: { status: deactivate ? "Deactivated" : "Active" }
            });
    };

    // ------------------------------------------------------------- meters

    function option(value, text) {
        const o = document.createElement("option");
        o.value = value;
        o.textContent = text;
        return o;
    }

    // Fill the owner list with the zone's active customers.
    async function loadCustomers(select, selectedId) {
        const placeholder = option("", "Loading customers...");
        select.replaceChildren(placeholder);

        const customers = await getJson("/ajax/meters/customers");

        // A newer dialog may have started another load on the same select.
        if (select.options[0] !== placeholder) return;

        const selected = select.selectedOptions[0];
        if (!customers) {
            if (!selected?.value) placeholder.textContent = "Could not load customers";
            return;
        }

        const options = customers.map(c => option(c.id, `${c.name} (${c.email})`));
        if (selected?.value && !options.some(item => item.value === selected.value)) {
            options.push(selected);
        }

        placeholder.textContent = options.length ? "Select customer" : "No active customers";
        select.replaceChildren(placeholder, ...options);

        const desiredId = selected?.value || (selectedId ? String(selectedId) : "");
        select.value = options.some(item => item.value === desiredId) ? desiredId : "";
    }

    function resetMeterDialog(title, submitText) {
        const form = document.querySelector("#meterDialog form");

        form.reset();
        form.elements.userId.replaceChildren(option("", "Loading customers..."));
        document.getElementById("meterCustomerStatus").hidden = true;
        form.elements.id.value = "";
        form.querySelector(".dialog-error").textContent = "";
        document.getElementById("meterDialogTitle").textContent = title;
        document.getElementById("meterSubmit").textContent = submitText;
        document.getElementById("meterNote").textContent =
            "The meter is created in your zone and starts as Active.";

        return form;
    }

    window.openAddMeter = async function () {
        const form = resetMeterDialog("Add Meter", "Create Meter");

        document.getElementById("meterAddCustomer").disabled = false;
        openDialog("meterDialog");
        await loadCustomers(form.elements.userId);
    };

    window.openEditMeter = async function (button) {
        const form = resetMeterDialog("Edit Meter", "Save Changes");
        const error = form.querySelector(".dialog-error");
        document.getElementById("meterAddCustomer").disabled = true;

        openDialog("meterDialog");

        const meter = await getJson(`/ajax/meters/${button.dataset.id}`);

        if (!meter) {
            error.textContent = "Could not load this meter.";
            return;
        }

        form.elements.id.value = meter.id;
        form.elements.meterNumber.value = meter.meterNumber;
        form.elements.address.value = meter.address;
        form.elements.tariffCategory.value = meter.tariffCategory;

        document.getElementById("meterAddCustomer").disabled = false;
        await loadCustomers(form.elements.userId, meter.userId);

        document.getElementById("meterNote").textContent =
            "The zone cannot be changed. Reassigning the meter moves it to " +
            "another customer in the same zone.";

        if (!form.elements.userId.value) {
            error.textContent =
                "The current owner is not active. Choose an active customer.";
        }
    };

    window.submitMeter = function (event) {
        const id = event.target.elements.id.value;

        return submitForm(
            event,
            id ? "PUT" : "POST",
            id ? `/ajax/meters/${id}` : "/ajax/meters",
            form => ({
                meterNumber: form.elements.meterNumber.value.trim(),
                userId: Number(form.elements.userId.value),
                address: form.elements.address.value.trim(),
                tariffCategory: form.elements.tariffCategory.value
            }));
    };

    window.openMeterStatusConfirm = function (button) {
        const action = button.dataset.action;
        const deactivate = action === "Deactivate";

        openConfirmFor(
            `${action} Meter`,
            `Are you sure you want to ${action.toLowerCase()} meter ` +
                `${button.dataset.name}?`,
            deactivate
                ? "The meter and its history are kept. You can re-activate it later."
                : "The customer and zone must both be active.",
            {
                method: "PATCH",
                url: `/ajax/meters/${button.dataset.id}/status`,
                body: { status: deactivate ? "Deactivated" : "Active" }
            });
    };

    // Only rows the user can see (not filtered out) are included.
    window.bulkDeactivateMeters = function (button) {
        const panel = button.closest(".panel");
        const ids = [...panel.querySelectorAll("input.row-select:checked")]
            .filter(box => box.closest("tr").style.display !== "none")
            .map(box => Number(box.dataset.id));

        if (ids.length === 0) {
            showToast("Select at least one meter.");
            return;
        }

        openConfirmFor(
            "Deactivate Selected Meters",
            `Deactivate ${ids.length} selected meter(s)?`,
            "Every selected meter must belong to your zone. Their history is kept.",
            {
                method: "POST",
                url: "/ajax/meters/bulk-deactivate",
                body: { ids }
            });
    };

    // -------------------------------------------------------------- zones

    function zoneBody(form) {
        const body = {
            name: form.elements.name.value.trim(),
            location: form.elements.location.value.trim(),
            pincode: form.elements.pincode.value.trim(),
            description: form.elements.description.value.trim(),
            latitude: Number(form.elements.latitude.value),
            longitude: Number(form.elements.longitude.value)
        };

        // The admin account is only created together with a new zone.
        if (!form.elements.id.value) {
            body.adminName = form.elements.adminName.value.trim();
            body.adminEmail = form.elements.adminEmail.value.trim();
            body.adminPhone = form.elements.adminPhone.value.trim();
        }

        return body;
    }

    const pinHint = "Enter a six-digit Indian PIN to fill in approximate coordinates.";
    let pinLookup;
    let autoCoordinates;

    window.lookupZonePincode = function (input) {
        pinLookup?.abort();
        const form = input.form;
        const fields = form.elements;
        const status = document.getElementById("zonePincodeStatus");
        const pin = input.value.trim();

        if (autoCoordinates && autoCoordinates.pin !== pin &&
            fields.latitude.value === autoCoordinates.latitude &&
            fields.longitude.value === autoCoordinates.longitude) {
            fields.latitude.value = "";
            fields.longitude.value = "";
        }
        autoCoordinates = null;
        status.textContent = pinHint;
        if (!input.validity.valid || !pin) return;

        const request = new AbortController();
        pinLookup = request;
        const latitude = fields.latitude.value;
        const longitude = fields.longitude.value;
        status.textContent = "Looking up coordinates?";

        setTimeout(async () => {
            if (request.signal.aborted || !form.closest("dialog").open) return;

            const coordinates = await getJson(`/ajax/zones/pincode/${pin}`, request.signal);
            if (request.signal.aborted || !form.closest("dialog").open || input.value !== pin) return;

            if (fields.latitude.value !== latitude || fields.longitude.value !== longitude) {
                status.textContent = "Your edited coordinates were kept.";
            } else if (coordinates) {
                fields.latitude.value = coordinates.latitude;
                fields.longitude.value = coordinates.longitude;
                autoCoordinates = { pin, latitude: fields.latitude.value, longitude: fields.longitude.value };
                status.textContent = "Approximate coordinates filled in. You can adjust them below.";
            } else {
                status.textContent = "Coordinates unavailable for this PIN. You can enter them below.";
            }
        }, 300);
    };

    function setZoneMode(form, adding) {
        pinLookup?.abort();
        autoCoordinates = null;
        document.getElementById("zonePincodeStatus").textContent = pinHint;
        const admin = document.getElementById("zoneAdminFields");

        // A disabled fieldset is skipped by the browser's field checks.
        admin.hidden = !adding;
        admin.disabled = !adding;

        document.getElementById("zoneDialogTitle").textContent =
            adding ? "Add Zone" : "Edit Zone";
        document.getElementById("zoneSubmit").textContent =
            adding ? "Create Zone" : "Save Changes";

        form.elements.id.value = "";
        form.querySelector(".dialog-error").textContent = "";
    }

    window.openAddZone = function () {
        const form = document.querySelector("#zoneDialog form");

        form.reset();
        setZoneMode(form, true);
        openDialog("zoneDialog");
    };

    window.openEditZone = async function (button) {
        const form = document.querySelector("#zoneDialog form");

        form.reset();
        setZoneMode(form, false);
        openDialog("zoneDialog");

        const zone = await getJson(`/ajax/zones/${button.dataset.id}`);

        if (!zone) {
            form.querySelector(".dialog-error").textContent =
                "Could not load this zone.";
            return;
        }

        form.elements.id.value = zone.id;
        form.elements.name.value = zone.name;
        form.elements.location.value = zone.location;
        form.elements.pincode.value = zone.pincode;
        form.elements.description.value = zone.description;
        form.elements.latitude.value = zone.latitude;
        form.elements.longitude.value = zone.longitude;
    };

    window.submitZone = function (event) {
        const id = event.target.elements.id.value;

        return submitForm(
            event,
            id ? "PUT" : "POST",
            id ? `/ajax/zones/${id}` : "/ajax/zones",
            zoneBody);
    };

    window.openZoneStatusConfirm = async function (button) {
        const action = button.dataset.action;
        const deactivate = action === "Deactivate";
        let note;

        if (deactivate) {
            // Show the affected counts before the admin confirms.
            const impact = await getJson(
                `/ajax/zones/${button.dataset.id}/impact`);

            if (!impact) {
                showToast("Could not load the affected meters. Try again.");
                return;
            }

            note =
                `This will also deactivate ${impact.affectedMeters} active ` +
                `meter(s) and ${impact.affectedUsers} user(s), including ` +
                "the Zone Admin. Their history is kept.";
        } else {
            note =
                "Only the zone is re-activated. Its users and meters stay " +
                "deactivated until you re-activate them individually.";
        }

        openConfirmFor(
            `${action} Zone`,
            `Are you sure you want to ${action.toLowerCase()} ` +
                `${button.dataset.name}?`,
            note,
            {
                method: "PATCH",
                url: `/ajax/zones/${button.dataset.id}/status`,
                body: { status: deactivate ? "Deactivated" : "Active" }
            });
    };

    // ------------------------------------------------------ shared dialog

    // Anything not wired above still uses the Phase 1 preview confirmation.
    const previewOpenConfirm = window.openConfirm;

    window.openConfirm = function (action) {
        pending = null;
        previewOpenConfirm(action);
        document.getElementById("confirmNote").textContent = PREVIEW_NOTE;
    };

    window.confirmAction = async function (button) {
        const action = pending;
        pending = null;

        if (!action) {
            confirmPreview();
            return;
        }

        button.disabled = true;
        const result = await send(action.method, action.url, action.body);
        button.disabled = false;

        document.getElementById("confirmDialog").close();

        if (result.ok) {
            done(result.message);
        } else {
            showToast(result.message);
        }
    };
})();
