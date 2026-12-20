const awaazOsmAttribution =
    '&copy; <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer">OpenStreetMap contributors</a>';

function awaazMap(element, markers, emptyText) {
    element.innerHTML = "";
    element.classList.remove("map-error");
    const map = L.map(element, { center: [20, 0], zoom: 2, zoomControl: true, worldCopyJump: true });
    const tileLayer = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: awaazOsmAttribution
    }).addTo(map);
    let tileErrorShown = false;
    tileLayer.on("tileerror", () => {
        if (tileErrorShown) return;
        tileErrorShown = true;
        showMapMessage(element, "Map tiles could not be loaded. Check your internet connection and try again.");
        element.classList.add("map-error");
    });

    addFullscreenControl(map);
    addLocationControl(map);
    const valid = (markers || []).filter(marker =>
        Number.isFinite(Number(marker.latitude)) &&
        Number.isFinite(Number(marker.longitude)) &&
        (Number(marker.latitude) !== 0 || Number(marker.longitude) !== 0));
    if (!valid.length) {
        showMapMessage(element, emptyText);
        return map;
    }

    const bounds = L.latLngBounds();
    const pins = valid.map(marker => {
        const position = [Number(marker.latitude), Number(marker.longitude)];
        bounds.extend(position);
        const icon = L.divIcon({
            className: "awaaz-map-marker",
            html: `<span style="background-color:${escapeHtml(marker.color || "#198754")}"></span>`,
            iconSize: [18, 18],
            iconAnchor: [9, 9]
        });
        const detailsLink = marker.detailsUrl
            ? `<a class="awaaz-map-link" href="${escapeHtml(marker.detailsUrl)}">Open details</a>`
            : "";
        const pin = L.marker(position, { icon, title: marker.title })
            .addTo(map)
            .bindPopup(`<div class="awaaz-info-window"><strong>${escapeHtml(marker.title)}</strong>` +
                `<p>${escapeHtml(marker.details)}</p>${detailsLink}</div>`);
        return { pin, marker };
    });
    const tools = document.createElement("div");
    tools.className = "map-tools";
    tools.innerHTML = '<input class="form-control" type="search" aria-label="Filter loaded locations" placeholder="Filter loaded locations"><select class="form-select" aria-label="Location type"><option value="">All types</option></select><output></output>';
    (element.closest(".map-panel") || element).before(tools);
    const [search, category, total] = tools.children;
    const types = new Set(valid.map(m => m.type).filter(Boolean));
    types.forEach(type => category.add(new Option(type, type)));
    category.hidden = types.size < 2;
    function filter() {
        const visible = [];
        for (const { pin, marker } of pins) {
            if ((!category.value || marker.type === category.value) &&
                (marker.title + " " + marker.details).toLowerCase().includes(search.value.trim().toLowerCase())) {
                pin.addTo(map);
                visible.push(pin.getLatLng());
            } else pin.remove();
        }
        total.textContent = visible.length + " of " + pins.length + " locations";
        if (visible.length) map.fitBounds(visible, { padding: [40, 40], maxZoom: 15 });
    }
    search.oninput = category.onchange = filter;
    total.textContent = pins.length + " locations";
    map.fitBounds(bounds, { padding: [48, 48], maxZoom: 16 });
    return map;
}

async function awaazLoadMap(element, url, emptyText) {
    showMapMessage(element, "Loading map and locations...");
    try {
        const response = await fetch(url, { headers: { Accept: "application/json" } });
        if (!response.ok) throw new Error("Map data could not be loaded.");
        return awaazMap(element, await response.json(), emptyText);
    } catch {
        element.classList.add("map-error");
        showMapMessage(element, "Map data could not be loaded. Please try again.");
        return null;
    }
}

function addFullscreenControl(map) {
    const control = L.control({ position: "topleft" });
    control.onAdd = () => {
        const button = L.DomUtil.create("button", "awaaz-map-control");
        button.type = "button";
        button.title = "Toggle fullscreen map";
        button.setAttribute("aria-label", "Toggle fullscreen map");
        button.textContent = "⛶";
        L.DomEvent.disableClickPropagation(button);
        L.DomEvent.on(button, "click", () => {
            const container = map.getContainer();
            if (document.fullscreenElement) document.exitFullscreen();
            else if (container.requestFullscreen) container.requestFullscreen();
        });
        return button;
    };
    control.addTo(map);
}

function addLocationControl(map) {
    const control = L.control({ position: "topleft" });
    control.onAdd = () => {
        const button = L.DomUtil.create("button", "awaaz-map-control");
        button.type = "button";
        button.title = "Center map on my location";
        button.setAttribute("aria-label", "Center map on my location");
        button.textContent = "◎";
        L.DomEvent.disableClickPropagation(button);
        L.DomEvent.on(button, "click", () => {
            if (!navigator.geolocation) {
                showMapMessage(map.getContainer(), "Location is not supported by this browser.");
                return;
            }
            navigator.geolocation.getCurrentPosition(
                position => {
                    const location = [position.coords.latitude, position.coords.longitude];
                    map.setView(location, 15);
                    L.circleMarker(location, {
                        radius: 8, color: "#175c43", fillColor: "#198754", fillOpacity: .85
                    }).addTo(map).bindPopup("Your current location").openPopup();
                },
                () => showMapMessage(map.getContainer(), "Location permission was not granted."),
                { enableHighAccuracy: true, timeout: 10000 });
        });
        return button;
    };
    control.addTo(map);
}

function showMapMessage(element, message) {
    let messageElement = element.querySelector(".awaaz-map-message");
    if (!messageElement) {
        messageElement = document.createElement("div");
        messageElement.className = "awaaz-map-message";
        messageElement.setAttribute("role", "status");
        element.appendChild(messageElement);
    }
    messageElement.textContent = message;
    if (element.classList.contains("leaflet-container")) {
        const dismiss = document.createElement("button");
        dismiss.className = "btn btn-light";
        dismiss.textContent = "Dismiss";
        dismiss.onclick = () => messageElement.remove();
        messageElement.append(dismiss);
    }
}

function escapeHtml(value) {
    return String(value).replace(/[&<>"']/g, character => ({
        "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#039;"
    }[character]));
}
