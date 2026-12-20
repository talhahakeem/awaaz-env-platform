(() => {
    "use strict";

    const element = (tag, css, text) => {
        const node = document.createElement(tag);
        node.className = css;
        if (text) node.textContent = text;
        return node;
    };
    const source = result => {
        const provider = result.provider === "groq" ? "Groq" : result.provider === "gemini" ? "Gemini" : "AI";
        return element("span", "eco-source", result.fromAi ? "Suggested by " + provider : "Suggested locally");
    };
    const failed = "The assistant is temporarily unavailable. Try again or continue manually.";
    const send = async (form, url, body) => {
        const controller = new AbortController();
        const timeout = setTimeout(() => controller.abort(), 16000);
        try {
            const response = await fetch(url, {
                method: "POST", credentials: "same-origin", redirect: "error", signal: controller.signal,
                headers: {
                    "Content-Type": "application/json",
                    RequestVerificationToken: form.elements.namedItem("__RequestVerificationToken").value
                },
                body: JSON.stringify(body)
            });
            if (response.status === 429) return { error: "Please wait a minute before asking again." };
            if (response.status === 413) return { error: "Shorten the text before trying again." };
            if (response.status === 400) {
                const data = await response.json().catch(() => null);
                return { error: data?.message || "Refresh this page and try again." };
            }
            if (response.ok) return await response.json();
        } catch {
            // Keep the current form and any user-entered text available.
        } finally {
            clearTimeout(timeout);
        }
        return { error: failed };
    };

    const widget = document.querySelector(".eco-widget");
    const dialog = widget?.querySelector("dialog");
    if (dialog?.showModal) {
        const form = dialog.querySelector("form");
        const input = form.querySelector("input[required]");
        const log = dialog.querySelector(".eco-log");
        const scroll = dialog.querySelector(".eco-scroll");
        const typing = dialog.querySelector(".eco-typing");
        const chips = dialog.querySelectorAll(".eco-prompts button");
        const launcher = widget.querySelector(".eco-launch");
        widget.hidden = false;
        launcher.onclick = () => dialog.showModal();
        dialog.querySelector(".btn-close").onclick = () => dialog.close();
        dialog.onclose = () => launcher.focus({ preventScroll: true });
        dialog.onclick = event => {
            if (event.target !== dialog) return;
            const bounds = dialog.getBoundingClientRect();
            if (event.clientX < bounds.left || event.clientX > bounds.right ||
                event.clientY < bounds.top || event.clientY > bounds.bottom) dialog.close();
        };
        async function ask(message) {
            if (!message || !typing.hidden) return;
            const question = element("div", "eco-question", message);
            log.append(question);
            while (log.childElementCount > 19) log.firstElementChild.remove();
            typing.hidden = false;
            form.querySelector("button").disabled = true;
            for (const chip of chips) chip.disabled = true;
            scroll.scrollTop = scroll.scrollHeight;
            try {
                const result = await send(form, form.action, { message });
                const answer = element("div", "eco-answer");
                if (result.error) answer.textContent = result.error;
                else {
                    answer.append(source(result), element("p", "", result.answer));
                    const links = element("div", "eco-links");
                    for (const link of result.links) {
                        const target = new URL(link.url, window.location.origin);
                        if (target.origin !== window.location.origin) continue;
                        const anchor = element("a", "", link.label);
                        anchor.href = target.href;
                        links.append(anchor);
                    }
                    answer.append(links);
                }
                log.append(answer);
            } finally {
                typing.hidden = true;
                form.querySelector("button").disabled = false;
                for (const chip of chips) chip.disabled = false;
                scroll.scrollTop = Math.min(scroll.scrollHeight, question.offsetTop - 12);
            }
        }
        for (const chip of chips) chip.onclick = () => ask(chip.textContent.trim());
        form.onsubmit = event => {
            event.preventDefault();
            if (!typing.hidden) return;
            const message = input.value.trim();
            input.value = "";
            ask(message);
            input.focus();
        };
    }

    for (const helper of document.querySelectorAll("[data-helper]")) {
        const kind = helper.dataset.helper;
        const report = kind === "noise" || kind === "plantation";
        const campaign = kind === "campaign";
        const form = helper.closest("form");
        const field = id => form.querySelector("#" + id);
        const value = id => field(id)?.value.trim() || "";
        const button = helper.querySelector(".eco-suggest");
        const result = helper.querySelector(".eco-result");
        const feedback = helper.querySelector(".eco-feedback");
        const category = field(kind === "noise" ? "NoiseCategoryId" : "Title");
        const editor = field(campaign ? "Content" : "Description");
        helper.hidden = false;

        function payload() {
            if (report) return {
                kind, title: category.value ? category.selectedOptions[0].textContent.trim() : "",
                description: value("Description"), location: value("LocationDescription"),
                latitude: value("Latitude") || null, longitude: value("Longitude") || null
            };
            return {
                title: value("Title"), date: value(campaign ? "StartsAtUtc" : "StartAtUtc") || null,
                location: value(campaign ? "draft-area" : "LocationDescription"),
                ...(campaign ? { language: Number(value("Language")), category: Number(value("Category")) } : {})
            };
        }

        function dismiss() {
            result.hidden = true;
            result.replaceChildren();
            feedback.textContent = "";
        }
        form.addEventListener("input", event => {
            if (event.target.type !== "file" && !result.hidden) dismiss();
        });

        function offer(label, target, replacement) {
            const use = element("button", "btn btn-sm btn-success", label);
            use.type = "button";
            use.onclick = () => {
                const previous = target.value;
                target.value = replacement;
                target.dispatchEvent(new Event("input", { bubbles: true }));
                target.dispatchEvent(new Event("change", { bubbles: true }));
                target.focus();
                const undo = element("button", "eco-undo", "Undo");
                undo.type = "button";
                undo.onclick = () => {
                    target.value = previous;
                    target.dispatchEvent(new Event("input", { bubbles: true }));
                    target.dispatchEvent(new Event("change", { bubbles: true }));
                    target.focus();
                    dismiss();
                };
                feedback.replaceChildren(report ? "Category updated. " : "Draft inserted. You can edit it before saving. ", undo);
                target.addEventListener("input", () => undo.remove(), { once: true });
            };
            result.append(use);
        }

        function showReport(data) {
            const row = element("div", "eco-verdict");
            const level = element("strong", "eco-priority", data.priority + " priority");
            level.dataset.level = data.priority;
            row.append(element("strong", "", data.category || "No active category available"), level);
            result.append(row, element("p", "", data.reason));
            if (data.duplicate === true) {
                result.append(element("p", "eco-warning", "Possible duplicate. A similar report was filed nearby in the last 30 days. Check your reports before submitting."));
            } else if (data.duplicate === null) {
                const missing = !value("LocationDescription") && !Number(value("Latitude")) && !Number(value("Longitude"));
                result.append(element("p", "eco-note", missing
                    ? "Add a location and ask again to check for nearby duplicates."
                    : "Nearby reports could not be compared this time."));
            }
            const option = [...category.options].find(item => item.value && item.textContent.trim() === data.category);
            if (option && option.value !== category.value) offer("Use this category", category, option.value);
        }

        button.onclick = async () => {
            dismiss();
            const body = payload();
            if (report ? body.description.length < 5 : !body.title) {
                feedback.textContent = report ? "Describe the issue in at least five characters first." : "Add a title first.";
                (report ? editor : field("Title")).focus();
                return;
            }
            button.disabled = true;
            button.setAttribute("aria-busy", "true");
            feedback.textContent = report ? "Checking the category and nearby reports…" : "Preparing your draft…";
            try {
                const data = await send(form, helper.dataset.endpoint, body);
                if (JSON.stringify(body) !== JSON.stringify(payload())) {
                    feedback.textContent = "The details changed. Ask again for an updated suggestion.";
                    return;
                }
                feedback.textContent = data.error || "";
                if (data.error) return;
                result.append(source(data));
                if (report) showReport(data);
                else {
                    const draft = data.description + "\n\n" + data.highlights.map(text => "• " + text).join("\n");
                    const preview = element("p", "eco-copy", draft);
                    preview.dir = body.language === 1 ? "rtl" : "auto";
                    result.append(preview);
                    offer(editor.value.trim() ? "Replace text with draft" : "Use this draft", editor, draft);
                }
                result.hidden = false;
            } finally {
                button.disabled = false;
                button.removeAttribute("aria-busy");
            }
        };
    }
})();
