const awaazOsmAttribution =
    '&copy; <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer">OpenStreetMap contributors</a>';

function awaazMap(element, markers, emptyText) {
    element.innerHTML = "";
    element.classList.remove("map-error");
    if (!window.L) { showMapMessage(element, "Map unavailable. Check your connection and retry."); return null; }
    const animate = !window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const map = L.map(element, { zoomAnimation: animate, fadeAnimation: animate, markerZoomAnimation: animate, center: [20, 0], zoom: 2, zoomControl: true, worldCopyJump: true });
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
            html: '<svg width="34" height="43" viewBox="0 0 34 43" aria-hidden="true"><path fill="' +
                (/^#[0-9a-f]{6}$/i.test(marker.color) ? marker.color : "#059669") +
                '" stroke="white" stroke-width="2" d="M17 41Q2 26 2 17a15 15 0 0 1 30 0q0 10-15 24Z"/><circle cx="17" cy="17" r="6" fill="white"/></svg>',
            iconSize: [34, 43],
            iconAnchor: [17, 42],
            popupAnchor: [0, -40]
        });
        const image = marker.imageUrl ? `<img alt="" src="${escapeHtml(marker.imageUrl)}">` : "";
        const detailsLink = marker.detailsUrl && marker.detailsUrl !== location.pathname
            ? `<a class="awaaz-map-link" href="${escapeHtml(marker.detailsUrl)}">Open details</a>`
            : "";
        const pin = L.marker(position, { icon, title: marker.title })
            .addTo(map)
            .bindPopup(`<div class="awaaz-info-window">${image}<strong>${escapeHtml(marker.title)}</strong>` +
                `<p>${escapeHtml(marker.details)}</p>${detailsLink}</div>`);
        return { pin, marker };
    });
    const tools = document.createElement("div");
    tools.className = "map-tools";
    tools.innerHTML = '<input class="form-control" type="search" aria-label="Filter loaded locations" placeholder="Filter loaded locations"><select class="form-select" aria-label="Location type"><option value="">All types</option></select><output></output>';
    if (valid.length > 1 || valid[0].type) element.before(tools);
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
        if (visible.length) map.fitBounds(visible, { animate, padding: [40, 40], maxZoom: 15 });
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
        button.innerHTML = '<svg class="icon"><path d="M4 9V4h5m6 0h5v5m0 6v5h-5M9 20H4v-5"/></svg>';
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
        button.innerHTML = '<svg class="icon"><use href="#pin"/></svg>';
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
    if (message.startsWith("Loading")) {
        const spinner = document.createElement("span");
        spinner.className = "spinner-border text-success";
        messageElement.prepend(spinner);
    } else {
        messageElement.insertAdjacentHTML("afterbegin", '<svg aria-hidden="true"><use href="#empty"/></svg>');
        const link = document.createElement("a");
        link.href = element.id === "events-map" ? "/PlantationEvents" : location.href;
        link.textContent = element.id === "events-map" ? "Browse events" : "Refresh map";
        messageElement.append(link);
    }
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
