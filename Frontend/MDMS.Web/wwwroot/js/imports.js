(function () {
    let kind = "";
    const dialog = document.getElementById("importDialog");
    if (!dialog) return;

    const form = document.getElementById("importForm");
    const file = document.getElementById("importFile");
    const summary = document.getElementById("importSummary");
    const rows = document.getElementById("importRows");
    const error = form.querySelector(".dialog-error");
    const previewButton = document.getElementById("previewImportButton");
    const commitButton = document.getElementById("commitImportButton");

    window.openImport = function (feature) {
        kind = feature;
        document.getElementById("importTitle").textContent =
            `Import ${feature === "customers" ? "Customers" : "Meters"}`;
        document.getElementById("importFormat").textContent = feature === "customers"
            ? "Required columns, in order: name,email,phone. Phone must be 10 digits."
            : "Required columns, in order: meterid,customeremail,address,tariff. Customer email must belong to an active customer in your zone.";
        form.reset();
        clearPreview();
        dialog.showModal();
    };

    file.addEventListener("change", clearPreview);

    function clearPreview() {
        summary.textContent = "";
        rows.replaceChildren();
        error.textContent = "";
        commitButton.hidden = true;
        commitButton.disabled = true;
    }

    async function submit(operation) {
        const body = new FormData(form);
        const response = await fetch(`/ajax/imports/${kind}/${operation}`, {
            method: "POST",
            body,
            credentials: "same-origin"
        });
        if (response.redirected) {
            location.href = response.url;
            throw new Error("Your session expired.");
        }
        const result = await response.json().catch(() => ({}));
        if (!response.ok) {
            if (result.rows) renderRows(result.rows);
            throw new Error(result.message || "Import request failed.");
        }
        return result;
    }

    window.previewImport = async function (event) {
        event.preventDefault();
        clearPreview();
        if (!form.reportValidity()) return;
        previewButton.disabled = true;
        try {
            const result = await submit("preview");
            summary.textContent = `${result.valid} valid, ${result.invalid} invalid of ${result.total} rows. ` +
                "The import is all-or-nothing.";
            renderRows(result.rows || []);
            commitButton.hidden = result.valid === 0 || result.invalid > 0;
            commitButton.disabled = commitButton.hidden;
        } catch (e) {
            error.textContent = e.message;
        } finally {
            previewButton.disabled = false;
        }
    };

    window.commitImport = async function () {
        if (!file.files.length || commitButton.disabled) return;
        commitButton.disabled = true;
        previewButton.disabled = true;
        try {
            const result = await submit("commit");
            dialog.close();
            sessionStorage.setItem("mdms-toast", result.message || "Import completed.");
            location.reload();
        } catch (e) {
            error.textContent = e.message;
            commitButton.disabled = false;
        } finally {
            previewButton.disabled = false;
        }
    };

    function renderRows(items) {
        rows.replaceChildren();
        for (const item of items) {
            const line = document.createElement("div");
            line.className = item.errors?.length ? "text-danger" : "text-success";
            line.textContent = `Row ${item.line}: ${item.errors?.length ? item.errors.join(" ") : "Ready to import."}`;
            rows.append(line);
        }
    }
})();
