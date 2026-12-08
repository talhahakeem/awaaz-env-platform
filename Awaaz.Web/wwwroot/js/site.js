// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

const allowedImageTypes = new Set(["image/jpeg", "image/png", "image/gif", "image/webp"]);
const maximumImageBytes = 50 * 1024 * 1024;

document.querySelectorAll('input[type="file"][data-image-preview]').forEach(input => {
    const form = input.closest("form");
    const preview = form?.querySelector("[data-preview-output]");
    const feedback = form?.querySelector("[data-file-feedback]");
    input.addEventListener("change", () => {
        if (feedback) feedback.textContent = "";
        if (preview) preview.replaceChildren();
        const file = input.files?.[0];
        if (!file) return;
        if (!allowedImageTypes.has(file.type) || file.size > maximumImageBytes) {
            input.value = "";
            if (feedback) feedback.textContent = file.size > maximumImageBytes
                ? "Choose an image smaller than 50 MB."
                : "Choose a JPEG, PNG, GIF, or WebP image.";
            return;
        }
        if (preview) {
            const image = document.createElement("img");
            image.src = URL.createObjectURL(file);
            image.alt = "Selected image preview";
            image.className = "upload-preview";
            image.onload = () => URL.revokeObjectURL(image.src);
            preview.append(image);
        }
    });
});

document.querySelectorAll("form.js-upload-form").forEach(form => {
    form.addEventListener("submit", event => {
        const button = form.querySelector('button[type="submit"]');
        if (!form.checkValidity()) return;
        if (form.dataset.submitting === "true") {
            event.preventDefault();
            return;
        }
        form.dataset.submitting = "true";
        if (button) {
            button.disabled = true;
            button.dataset.originalText = button.textContent || "Submit";
            button.innerHTML = '<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>Uploading…';
            button.setAttribute("aria-busy", "true");
        }
    });
});
