// Switch themes and save the preference.
function toggleTheme() {
  const root = document.documentElement;

  const theme = root.dataset.theme === "dark" ? "light" : "dark";

  root.dataset.theme = theme;
  updateThemeButton();
  ChartTheme.refresh();

  localStorage.setItem("mdms-theme", theme);
}

// Sync the theme button with the current theme.
function updateThemeButton() {
  const darkMode = document.documentElement.dataset.theme === "dark";
  document
    .querySelector(".theme-button")
    ?.setAttribute("aria-pressed", String(darkMode));
}

const mobileNavigation = matchMedia("(max-width: 800px)");

// Update the navigation button's expanded state.
function updateSidebarButton() {
  const sidebar = document.getElementById("sidebar");
  if (!sidebar) return;

  const expanded = mobileNavigation.matches
    ? sidebar.classList.contains("mobile-open")
    : !sidebar.classList.contains("collapsed");
  document
    .querySelector("[aria-controls=sidebar]")
    ?.setAttribute("aria-expanded", String(expanded));
}

// Show or hide navigation for the current screen size.
function toggleSidebar() {
  const sidebar = document.getElementById("sidebar");

  if (!sidebar) return;

  if (mobileNavigation.matches) {
    sidebar.classList.toggle("mobile-open");
  } else {
    sidebar.classList.toggle("collapsed");
  }

  updateSidebarButton();
}

// Show or mask a password field.
function togglePassword(id) {
  const input = document.getElementById(id);

  if (!input) return;

  input.type = input.type === "password" ? "text" : "password";
}

// Display a temporary notification.
function showToast(message) {
  const toast = document.getElementById("toast");

  if (!toast) {
    alert(message);
    return;
  }

  toast.textContent = message;
  toast.hidden = false;

  setTimeout(() => {
    toast.hidden = true;
  }, 4000);
}

// Acknowledge a preview form submission without saving it.
function previewSubmit(event) {
  event.preventDefault();
  event.target.closest("dialog")?.close();

  showToast(
    "Validation successful. " + "No database changes were made in Phase 1.",
  );
}

// Tell the user when an action is planned for a later phase.
function previewAction(action) {
  showToast(action + " will be implemented in Phase 2.");
}

// Open the requested modal dialog.
function openDialog(id) {
  document.getElementById(id)?.showModal();
}

// Save profile security and notification preferences through same-origin
// MVC endpoints. The JWT remains server-side in the session.
async function profileRequest(event, url, body, successMessage) {
  event.preventDefault();
  const form = event.target;
  const button = form.querySelector(
    'button[type="submit"], button:not([type])',
  );
  const csrf = document.querySelector('meta[name="csrf-token"]')?.content ?? "";
  const error = form.querySelector(".profile-error");
  if (error) error.textContent = "";
  if (button) button.disabled = true;
  try {
    const response = await fetch(url, {
      method: "PUT",
      credentials: "same-origin",
      headers: {
        "Content-Type": "application/json",
        RequestVerificationToken: csrf,
        Accept: "application/json",
      },
      body: JSON.stringify(body),
    });
    const data = await response.json().catch(() => ({}));
    if (response.redirected) {
      location.href = response.url;
      return;
    }
    if (!response.ok) throw new Error(data.message || "The request failed.");
    form.reset();
    showToast(data.message || successMessage);
  } catch (error) {
    if (error) showToast(error.message || "Unable to reach the server.");
  } finally {
    if (button) button.disabled = false;
  }
}

function saveProfilePassword(event) {
  const form = event.target;
  const password = form.elements.newPassword.value;
  const confirm = form.elements.confirmPassword.value;
  if (password !== confirm) {
    form.elements.confirmPassword.setCustomValidity("Passwords do not match.");
    form.elements.confirmPassword.reportValidity();
    return;
  }
  form.elements.confirmPassword.setCustomValidity("");
  profileRequest(
    event,
    "/ajax/profile/password",
    {
      currentPassword: form.elements.currentPassword.value,
      newPassword: password,
    },
    "Password changed successfully.",
  ).then(() => {
    form.elements.currentPassword.value = "";
    form.elements.newPassword.value = "";
    form.elements.confirmPassword.value = "";
  });
}

function saveNotificationPreferences(event) {
  const form = event.target;
  profileRequest(
    event,
    "/ajax/profile/notifications",
    {
      emailEnabled: form.elements.emailEnabled.checked,
      smsEnabled: form.elements.smsEnabled.checked,
    },
    "Notification preferences saved.",
  );
}

function saveProfileDetails(event) {
  // Profile details are deliberately not included in this focused patch;
  // retain the existing preview behaviour until its corresponding endpoint is wired.
  previewSubmit(event);
}

// Check that the passwords match and show the preview result.
function validatePassword(event, redirect = false) {
  event.preventDefault();

  const form = event.target;

  const password = form.elements.password;
  const confirm = form.elements.confirmPassword;

  confirm.setCustomValidity("");

  if (password.value !== confirm.value) {
    confirm.setCustomValidity("Passwords do not match.");

    confirm.reportValidity();

    confirm.addEventListener(
      "input",
      () => {
        confirm.setCustomValidity("");
      },
      { once: true },
    );

    return;
  }

  if (redirect) {
    location.href = "/password-updated";
  } else {
    showToast("Passwords validated. No password was changed.");
  }
}

const compactTables = matchMedia("(min-width: 900px) and (max-height: 900px)");

// Refresh all data tables.
function renderTables() {
  document
    .querySelectorAll(".mdms-table")
    .forEach((table) => renderTable(table.closest(".panel")));
}

// Show the current page of matching rows and update pagination.
function renderTable(panel) {
  const table = panel.querySelector(".mdms-table");

  if (!table) return;

  const rows = Array.from(table.querySelectorAll("tbody tr"));

  const filtered = rows.filter((row) => row.dataset.filtered !== "true");

  const dashboard = panel.closest(".dashboard-workspace");
  const pageSize = compactTables.matches ? (dashboard ? 3 : 5) : 10;
  const totalPages = Math.max(1, Math.ceil(filtered.length / pageSize));

  let page = Number(panel.dataset.page || 1);

  page = Math.min(Math.max(page, 1), totalPages);

  panel.dataset.page = page;

  rows.forEach((row) => {
    row.style.display = "none";
  });

  filtered.slice((page - 1) * pageSize, page * pageSize).forEach((row) => {
    row.style.display = "";
  });

  updateMeterSelection(panel);

  const controls = panel.querySelector(".pagination-controls");
  if (!controls) return;

  const [previous, next] = controls.querySelectorAll("button");
  previous.disabled = page === 1;
  next.disabled = page === totalPages;

  const info = controls.querySelector(".page-info");

  if (info) {
    info.textContent =
      `Page ${page} of ${totalPages} · ` + `${filtered.length} records`;
  }
}

// Filter rows by their text and return to the first page.
function searchTable(input) {
  const panel = input.closest(".panel");

  const term = input.value.toLowerCase();

  panel.querySelectorAll("tbody tr").forEach((row) => {
    row.dataset.filtered = !row.textContent.toLowerCase().includes(term);
  });

  panel.dataset.page = 1;

  renderTable(panel);
}

// Move to the previous or next page of records.
function changePage(button, direction) {
  const panel = button.closest(".panel");

  panel.dataset.page = Number(panel.dataset.page || 1) + direction;

  renderTable(panel);
  panel.querySelector(".table-responsive").scrollTop = 0;
}

// Sort by the selected column and toggle the sort direction.
function sortTable(header) {
  const table = header.closest("table");
  const body = table.querySelector("tbody");
  const index = header.cellIndex;

  const ascending = header.dataset.direction !== "asc";

  header.dataset.direction = ascending ? "asc" : "desc";

  const rows = Array.from(body.rows);

  rows.sort((a, b) => {
    const first = a.cells[index].textContent.trim();
    const second = b.cells[index].textContent.trim();

    const result = first.localeCompare(second, undefined, { numeric: true });

    return ascending ? result : -result;
  });

  rows.forEach((row) => body.appendChild(row));

  renderTable(table.closest(".panel"));
}

function visibleMeterSelections(panel) {
  return [...panel.querySelectorAll("tbody .row-select")].filter(
    (box) => box.closest("tr").style.display !== "none",
  );
}

function updateMeterSelection(panel) {
  const action = panel.querySelector("[data-bulk-meter-action]");
  if (!action) return;

  const all = panel.querySelector("thead .table-selection input");
  const boxes = visibleMeterSelections(panel);
  const count = boxes.filter((box) => box.checked).length;

  all.disabled = boxes.length === 0;
  all.checked = count > 0 && count === boxes.length;
  all.indeterminate = count > 0 && count < boxes.length;
  action.textContent = count
    ? `Deactivate selected (${count})`
    : "Deactivate selected";
}

function selectAll(input) {
  const panel = input.closest(".panel");
  visibleMeterSelections(panel).forEach((box) => {
    box.checked = input.checked;
  });
  updateMeterSelection(panel);
}

// Initialize navigation, table pagination, and loading feedback.
document.addEventListener("DOMContentLoaded", () => {
  updateThemeButton();
  updateSidebarButton();
  mobileNavigation.addEventListener("change", updateSidebarButton);

  renderTables();
  compactTables.addEventListener("change", renderTables);

  const loader = document.getElementById("loader");

  if (loader) {
    document.querySelectorAll(".sidebar a").forEach((element) => {
      element.addEventListener("click", () => {
        loader.hidden = false;
      });
    });

    document.querySelectorAll(".filter-bar").forEach((form) => {
      form.addEventListener("submit", () => {
        loader.hidden = false;
      });
    });

    window.addEventListener("pageshow", () => {
      loader.hidden = true;
    });
  }
});

// Show the selected panel within its tab group.
function switchTab(button, targetId) {
  const container = button.closest(".mdms-tabs");

  container.querySelectorAll("button").forEach((tab) => {
    tab.classList.remove("active");
  });

  button.classList.add("active");

  container
    .closest(".profile-tabs, .zone-detail-tabs")
    .querySelectorAll(".tab-content")
    .forEach((content) => {
      content.hidden = true;
    });

  const target = document.getElementById(targetId);

  if (target) {
    target.hidden = false;
  }
}

// Open the profile tab linked in the URL.
document.addEventListener("DOMContentLoaded", () => {
  const hash = location.hash;

  if (hash === "#notifications") {
    document.querySelector('[onclick*="notificationsTab"]')?.click();
  }

  if (hash === "#settings") {
    document.querySelector('[onclick*="securityTab"]')?.click();
  }
});

// Open the edit dialog with the selected record's values.
function openEdit(button) {
  document.getElementById("editId").value = button.dataset.id;

  document.getElementById("editName").value = button.dataset.name || "";

  const status = document.getElementById("editStatus");
  status.value =
    button.dataset.status === "Deactivated" ? "Deactivated" : "Active";

  openDialog("editDialog");
}

// Show a confirmation dialog for the selected action.
function openConfirm(action) {
  document.getElementById("confirmTitle").textContent = action + " Record";

  document.getElementById("confirmMessage").textContent =
    `Are you sure you want to ${action.toLowerCase()} this record?`;

  openDialog("confirmDialog");
}

// Close the dialog and acknowledge the preview confirmation.
function confirmPreview() {
  document.getElementById("confirmDialog").close();

  showToast(
    "Confirmation preview completed. " + "No database changes were made.",
  );
}

// Submit the form for validation and display the result.
async function validatePreviewForm(event) {
  event.preventDefault();

  const form = event.target;

  const errorBox = form.querySelector(".validation-errors");

  errorBox.textContent = "";

  try {
    const response = await fetch(form.action, {
      method: "POST",
      body: new FormData(form),
    });

    const result = await response.json();

    if (!response.ok) {
      errorBox.textContent = result.errors?.join(" ") || "Validation failed.";

      return;
    }

    form.closest("dialog")?.close();

    showToast(result.message);
  } catch {
    errorBox.textContent = "Unable to validate the form.";
  }
}

// Reject a date range whose start is after its end.
document.addEventListener(
  "submit",
  (event) => {
    const form = event.target;

    const from = form.querySelector('input[name="from"]');

    const to = form.querySelector('input[name="to"]');

    if (from && to && from.value && to.value && from.value > to.value) {
      event.preventDefault();
      event.stopPropagation();

      const message = "From date must be before or equal to To date.";
      if (form.closest("dialog")) {
        to.setCustomValidity(message);
        to.reportValidity();
        form.addEventListener("input", () => to.setCustomValidity(""), {
          once: true,
        });
      } else {
        showToast(message);
      }

      const loader = document.getElementById("loader");

      if (loader) {
        loader.hidden = true;
      }
    }
  },
  true,
);
// Hide the page loader after navigation.
function hidePageLoader() {
  const loader = document.getElementById("pageLoader");

  if (loader) {
    loader.style.display = "none";
  }
}

window.addEventListener("load", hidePageLoader);

window.addEventListener("pageshow", hidePageLoader);

const ChartTheme = {
  colors: ["#3d7bd9", "#ce7b18", "#9364d4", "#178e9e", "#d55578"],

  categoryColors(values) {
    return values.map((_, index) => this.colors[index % this.colors.length]);
  },

  // Apply theme colors to the chart legend and axes.
  apply(chart) {
    const styles = getComputedStyle(document.documentElement);
    const text = styles.getPropertyValue("--muted").trim();
    const border = styles.getPropertyValue("--border").trim();

    chart.options.plugins.legend.labels.color = text;
    for (const [axis, scale] of Object.entries(chart.options.scales)) {
      scale.ticks.color = text;
      scale.grid.color = border;
      if (axis === "x") scale.grid.display = false;
      scale.border.display = false;
    }
  },

  // Redraw existing charts using the current theme.
  refresh() {
    if (typeof Chart === "undefined") return;

    for (const chart of Object.values(Chart.instances)) {
      this.apply(chart);
      chart.update("none");
    }
  },
};

// Expose functions used by inline HTML event handlers.
Object.assign(window, {
  toggleTheme,
  toggleSidebar,
  togglePassword,
  showToast,
  previewSubmit,
  previewAction,
  openDialog,
  profileRequest,
  saveProfilePassword,
  saveNotificationPreferences,
  saveProfileDetails,
  validatePassword,
  renderTables,
  renderTable,
  searchTable,
  changePage,
  sortTable,
  selectAll,
  switchTab,
  openEdit,
  openConfirm,
  confirmPreview,
  validatePreviewForm,
  hidePageLoader,
});
