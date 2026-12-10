// Enterprise zone map (Leaflet + OpenStreetMap tiles).
// Marker details are fetched on demand from the secured Backend API through
// this site's /ajax/map endpoints; all text is inserted with textContent.
(function () {
    const mapElement = document.getElementById("zone-map");
    const statusElement = document.getElementById("map-status");
    const listElement = document.getElementById("zone-list");

    if (!mapElement) return;

    if (!window.L) {
        statusElement.textContent = "The map library could not be loaded.";
        return;
    }

    const map = L.map(mapElement).setView([20.5937, 78.9629], 5);

    L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 18,
        attribution: "&copy; OpenStreetMap contributors"
    }).addTo(map);

    const markers = new Map();

    const hasLocation = zone =>
        Math.abs(zone.latitude) <= 90 &&
        Math.abs(zone.longitude) <= 180 &&
        !(zone.latitude === 0 && zone.longitude === 0);

    function text(tag, content, className) {
        const element = document.createElement(tag);
        element.textContent = content;
        if (className) element.className = className;
        return element;
    }

    function popupContent(summary) {
        const root = text("div", "", "zone-popup");
        root.append(text("h5", summary.name));

        const list = document.createElement("dl");

        const rows = [
            ["Location", summary.location],
            ["Status", summary.status],
            ["Zone admin", summary.admin],
            ["Customers", summary.customerCount.toLocaleString()],
            ["Meters", summary.meterCount.toLocaleString()],
            ["Monthly consumption",
                `${summary.monthlyConsumption.toLocaleString()} kWh`],
            ["Critical alerts", String(summary.criticalAlerts)]
        ];

        for (const [label, value] of rows) {
            list.append(
                text("dt", label),
                text("dd", value,
                    label === "Critical alerts" && summary.criticalAlerts > 0
                        ? "critical" : ""));
        }

        root.append(list);

        if (summary.periodEnd) {
            root.append(text("small",
                "Consumption: month to " +
                new Date(summary.periodEnd).toLocaleDateString(),
                "text-muted"));
        }

        return root;
    }

    async function loadSummary(zone, popup) {
        popup.setContent(text("div", "Loading..."));

        try {
            const res = await fetch(`/ajax/map/zones/${zone.id}`, {
                credentials: "same-origin",
                headers: { Accept: "application/json" }
            });

            if (!res.ok || res.redirected) throw new Error();

            popup.setContent(popupContent(await res.json()));
        } catch {
            popup.setContent(text("div", "Could not load this zone's details."));
        }
    }

    function addMarker(zone) {
        const marker = L.circleMarker([zone.latitude, zone.longitude], {
            radius: 12,
            weight: 2,
            color: "#ffffff",
            fillColor: zone.status === "Active" ? "#356bc0" : "#9ca3af",
            fillOpacity: 0.9
        }).addTo(map);

        const popup = L.popup({ minWidth: 230 });

        marker.bindPopup(popup);
        marker.bindTooltip(zone.name);
        marker.on("popupopen", () => loadSummary(zone, popup));

        markers.set(zone.id, marker);

        return marker;
    }

    function addRow(zone) {
        const row = document.createElement("tr");
        const located = hasLocation(zone);

        const button = text("button", "Show on map", "btn btn-sm btn-outline-primary");
        button.type = "button";
        button.disabled = !located;

        button.addEventListener("click", () => {
            const marker = markers.get(zone.id);

            if (marker) {
                map.setView(marker.getLatLng(), Math.max(map.getZoom(), 11));
                marker.openPopup();
            }
        });

        const action = text("td", "", "table-actions");
        action.append(button);

        row.append(
            text("td", zone.name),
            text("td", zone.location),
            text("td", zone.status),
            text("td", located
                ? `${zone.latitude.toFixed(4)}, ${zone.longitude.toFixed(4)}`
                : "Not set - edit the zone to add coordinates"),
            action);

        listElement.append(row);
    }

    async function init() {
        try {
            const res = await fetch("/ajax/map/zones", {
                credentials: "same-origin",
                headers: { Accept: "application/json" }
            });

            if (!res.ok || res.redirected) throw new Error();

            const zones = await res.json();
            const placed = zones.filter(hasLocation);

            zones.forEach(addRow);

            const layers = placed.map(addMarker);

            if (layers.length) {
                map.fitBounds(L.featureGroup(layers).getBounds().pad(0.4),
                    { maxZoom: 11 });
            }

            statusElement.textContent =
                `${placed.length} of ${zones.length} zone(s) shown on the map.`;
        } catch {
            statusElement.textContent =
                "Could not load zones. Check that the API is running and try again.";
        }
    }

    init();
})();
