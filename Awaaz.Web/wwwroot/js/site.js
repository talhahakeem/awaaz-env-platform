"use strict";

// Keep the real file input focusable and available to mobile camera and keyboard users.
document.querySelectorAll('input[type="file"][data-image-preview]').forEach(input => {
    const output = input.form.querySelector("[data-preview-output]");
    const feedback = input.form.querySelector("[data-file-feedback]");
    const zone = document.createElement("div");
    zone.className = "dropzone";
    zone.innerHTML = '<svg class="icon" aria-hidden="true"><use href="#upload"/></svg><strong>Drop an image or choose a file</strong><span>JPEG, PNG, GIF or WebP · Up to 50 MB</span>';
    input.before(zone);
    zone.append(input);
    input.addEventListener("dragover", () => zone.classList.add("dragging"));
    for (const type of ["dragleave", "drop"]) {
        input.addEventListener(type, () => zone.classList.remove("dragging"));
    }
    input.addEventListener("change", () => {
        output.replaceChildren();
        feedback.textContent = "";
        const file = input.files[0];
        if (!file) return;
        const mime = { jpg: "image/jpeg", jpeg: "image/jpeg", png: "image/png", gif: "image/gif", webp: "image/webp" };
        const extension = file.name.split(".").pop().toLowerCase();
        if (!file.size || file.size > 50 * 1024 * 1024 || mime[extension] !== file.type) {
            feedback.textContent = "Select a non-empty JPEG, PNG, GIF or WebP image up to 50 MB.";
            input.value = "";
            return;
        }
        const preview = new Image();
        preview.className = "upload-preview";
        preview.alt = "Selected image preview";
        const url = URL.createObjectURL(file);
        preview.onload = () => URL.revokeObjectURL(url);
        preview.onerror = () => {
            URL.revokeObjectURL(url);
            if (input.files[0] !== file) return;
            input.value = "";
            feedback.textContent = "Unable to open this image. Choose another file.";
            output.replaceChildren();
        };
        preview.src = url;
        const remove = document.createElement("button");
        remove.type = "button";
        remove.className = "btn btn-sm btn-outline-secondary ms-2";
        remove.textContent = "Remove image";
        remove.onclick = () => {
            input.value = "";
            output.replaceChildren();
            input.focus();
        };
        output.append(preview, file.name, remove);
    });
});

document.querySelector("#locate")?.addEventListener("click", event => {
    const feedback = document.querySelector("#location-feedback");
    const button = event.currentTarget;
    const fail = () => {
        button.disabled = false;
        feedback.textContent = "Location unavailable. Enter the coordinates manually.";
    };
    if (!navigator.geolocation) return fail();
    button.disabled = true;
    feedback.textContent = "Locating…";
    navigator.geolocation.getCurrentPosition(({coords}) => {
        document.getElementById("Latitude").value = coords.latitude.toFixed(6);
        document.getElementById("Longitude").value = coords.longitude.toFixed(6);
        document.getElementById("Latitude").dispatchEvent(new Event("input", { bubbles: true }));
        feedback.textContent = "Location added. Check the coordinates before submitting.";
        button.disabled = false;
    }, fail, { timeout: 10000, enableHighAccuracy: true });
});

document.querySelectorAll('input[type="password"]').forEach(field => {
    const wrap = document.createElement("div");
    wrap.className = "password-field";
    const button = document.createElement("button");
    button.type = "button";
    button.className = "icon-button";
    button.setAttribute("aria-controls", field.id);
    button.setAttribute("aria-label", "Show password");
    button.setAttribute("aria-pressed", "false");
    button.innerHTML = '<svg class="icon" aria-hidden="true"><use href="#eye"/></svg>';
    field.before(wrap);
    wrap.append(field, button);
    button.onclick = () => {
        const show = field.type === "password";
        field.type = show ? "text" : "password";
        button.setAttribute("aria-pressed", String(show));
        button.setAttribute("aria-label", show ? "Hide password" : "Show password");
    };
});

const confirmAction = document.getElementById("confirm-action");
document.addEventListener("submit", event => {
    const form = event.target;
    if (event.defaultPrevented || form.method !== "post") return;
    if (form.dataset.busy) {
        event.preventDefault();
        return;
    }
    const button = event.submitter || form.querySelector('button[type="submit"]');
    const decision = form.querySelector('[name="NewStatus"]')?.selectedOptions[0]?.textContent;
    const label = decision ? "Change status to " + decision : button?.textContent.trim();
    if (button && !button.dataset.confirmed && (decision || /approve|accept evidence|cancel|reject|archive|delete|remove|unpublish|sign out/i.test(label))) {
        event.preventDefault();
        confirmAction.querySelector("h2").textContent = label + "?";
        confirmAction.querySelector('[value="yes"]').className = /cancel|reject|archive|delete|remove/i.test(label)
            ? "btn btn-danger" : "btn btn-success";
        confirmAction.returnValue = "";
        confirmAction.onclose = () => {
            if (confirmAction.returnValue !== "yes") return;
            button.dataset.confirmed = "true";
            form.requestSubmit(button);
            delete button.dataset.confirmed;
        };
        confirmAction.showModal();
        return;
    }
    // Do not disable the submitter. Its name/value selects the evidence decision.
    form.dataset.busy = "true";
    if (button) {
        button.setAttribute("aria-busy", "true");
        button.insertAdjacentHTML("afterbegin", '<span class="spinner-border spinner-border-sm" aria-hidden="true"></span>');
    }
});
window.addEventListener("pageshow", () => {
    document.querySelectorAll("form[data-busy]").forEach(form => {
        delete form.dataset.busy;
        form.querySelectorAll("button[aria-busy]").forEach(button => {
            button.removeAttribute("aria-busy");
            button.querySelector(".spinner-border")?.remove();
        });
    });
});
