"use strict";
document.querySelectorAll(".bars").forEach(chart => {
    chart.onclick = event => {
        const chosen = event.target.closest("button");
        if (!chosen) return;
        chart.querySelectorAll("button").forEach(bar => bar.setAttribute("aria-pressed", bar === chosen));
        chart.nextElementSibling.textContent = chosen.firstElementChild.textContent + " · " + chosen.lastElementChild.textContent;
    };
});

document.querySelectorAll("main table").forEach(table => {
    let box = table.closest(".table-responsive");
    if (!box) {
        box = document.createElement("div");
        box.className = "table-responsive";
        table.before(box);
        box.append(table);
    }
    const rows = [...table.querySelectorAll("tbody tr")];
    if (rows.length < 2) return;
    const tools = document.createElement("div");
    tools.className = "map-tools";
    tools.innerHTML = '<input class="form-control" type="search" aria-label="Filter rows on this page" placeholder="Filter rows on this page"><output></output>';
    box.before(tools);
    const [input, result] = tools.children;
    input.oninput = () => {
        rows.forEach(row => row.hidden = !row.textContent.toLowerCase().includes(input.value.trim().toLowerCase()));
        result.textContent = rows.filter(row => !row.hidden).length + " matches";
    };
});
document.querySelectorAll("td").forEach(cell => {
    if (cell.children.length) return;
    const status = cell.textContent.trim();
    if (!/^(Pending|Approved|Resolved|Rejected|InReview|In Progress|Forwarded|PendingApproval)$/i.test(status)) return;
    const badge = document.createElement("span");
    badge.className = "badge bg-" + (/Approved|Resolved/i.test(status) ? "success" : /Rejected/i.test(status) ? "danger" : "warning");
    badge.textContent = status.replace(/([a-z])([A-Z])/g, "$1 $2");
    cell.replaceChildren(badge);
});
const dialog = document.querySelector("#confirm-action");
document.addEventListener("submit", event => {
    const button = event.submitter;
    if (!button || event.target.method !== "post" || button.dataset.confirmed) return;
    const action = new URL(button.getAttribute("formaction") || event.target.action, location.href).pathname;
    if (!/cancel|reject|archive|delete|remove|unpublish/i.test(button.textContent + " " + action)) return;
    event.preventDefault();
    dialog.returnValue = "";
    dialog.querySelector("h2").textContent = button.textContent.trim() + "?";
    dialog.onclose = () => {
        if (dialog.returnValue !== "yes") return;
        button.dataset.confirmed = "true";
        event.target.requestSubmit(button);
        delete button.dataset.confirmed;
    };
    dialog.showModal();
}, true);
document.querySelector("[data-share]")?.addEventListener("click", async event => {
    const button = event.currentTarget;
    try {
        await navigator.clipboard.writeText(button.dataset.share);
        button.textContent = "Link copied";
    } catch { window.prompt("Copy this verification link", button.dataset.share); }
});
