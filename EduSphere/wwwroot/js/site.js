document.addEventListener("DOMContentLoaded", () => {
    initSidebar();
    initRevealAnimations();
    initNotificationBadge();
    initBulkActions();
    initConfirmationModal();
});

function initSidebar() {
    const body = document.body;
    const toggle = document.querySelector("[data-sidebar-toggle]");
    const close = document.querySelector("[data-sidebar-close]");
    const links = document.querySelectorAll(".app-sidebar a");

    const openSidebar = () => body.classList.add("sidebar-open");
    const closeSidebar = () => body.classList.remove("sidebar-open");

    toggle?.addEventListener("click", openSidebar);
    close?.addEventListener("click", closeSidebar);

    links.forEach((link) => {
        link.addEventListener("click", () => {
            if (window.innerWidth <= 991) {
                closeSidebar();
            }
        });
    });

    window.addEventListener("keydown", (event) => {
        if (event.key === "Escape") {
            closeSidebar();
        }
    });

    window.addEventListener("resize", () => {
        if (window.innerWidth > 991) {
            closeSidebar();
        }
    });
}

function initRevealAnimations() {
    const autoRevealSelectors = [
        ".page-head",
        ".hero-panel",
        ".section-head",
        ".chip-bar",
        ".resource-card",
        ".table-card",
        ".detail-card",
        ".comment-card",
        ".notification-card",
        ".auth-card",
        ".auth-aside",
        ".empty-state",
        ".profile-tab-card",
        ".alert"
    ];

    autoRevealSelectors.forEach((selector) => {
        document.querySelectorAll(selector).forEach((element, index) => {
            if (!element.hasAttribute("data-reveal")) {
                element.setAttribute("data-reveal", "");
            }

            if (!element.style.transitionDelay) {
                element.style.transitionDelay = `${Math.min(index % 6, 5) * 70}ms`;
            }
        });
    });

    [
        ".resource-grid",
        ".notification-list",
        ".comment-stack",
        ".list-stack"
    ].forEach((selector) => {
        document.querySelectorAll(selector).forEach((container) => {
            Array.from(container.children).forEach((child, index) => {
                if (!child.hasAttribute("data-reveal")) {
                    child.setAttribute("data-reveal", "");
                }

                if (!child.style.transitionDelay) {
                    child.style.transitionDelay = `${Math.min(index, 7) * 75}ms`;
                }
            });
        });
    });

    const revealItems = Array.from(document.querySelectorAll("[data-reveal]"));
    if (revealItems.length === 0) {
        return;
    }

    revealItems.forEach((item) => {
        item.classList.add("reveal-ready");
    });

    if (!("IntersectionObserver" in window)) {
        revealItems.forEach((item) => item.classList.add("reveal-visible"));
        return;
    }

    const observer = new IntersectionObserver((entries) => {
        entries.forEach((entry) => {
            if (!entry.isIntersecting) {
                return;
            }

            entry.target.classList.add("reveal-visible");
            observer.unobserve(entry.target);
        });
    }, {
        threshold: 0.12,
        rootMargin: "0px 0px -8% 0px"
    });

    revealItems.forEach((item) => observer.observe(item));
}

function initNotificationBadge() {
    const badges = Array.from(document.querySelectorAll("[data-notification-badge], [data-notification-nav-badge]"));
    if (badges.length === 0) {
        return;
    }

    const endpointSource = document.querySelector("[data-notification-badge]");
    if (!(endpointSource instanceof HTMLElement)) {
        return;
    }

    const endpoint = endpointSource.dataset.endpoint;
    const updateBadge = (count) => {
        badges.forEach((badge) => {
            badge.textContent = String(count);
            badge.classList.toggle("d-none", count === 0);
        });
    };

    const refreshNotifications = async () => {
        if (!endpoint) {
            return;
        }

        try {
            const response = await fetch(endpoint, {
                credentials: "same-origin",
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });

            if (!response.ok) {
                return;
            }

            const data = await response.json();
            updateBadge(Number(data.count ?? 0));
        } catch {
            // Ignore transient polling failures.
        }
    };

    refreshNotifications();
    window.setInterval(refreshNotifications, 60000);
}

function initBulkActions() {
    const bulkItems = Array.from(document.querySelectorAll("[data-bulk-item]"));
    const selectAll = document.querySelector("[data-select-all]");
    const bulkError = document.querySelector("[data-bulk-error]");
    const bulkRejectModal = document.getElementById("bulkRejectModal");
    const singleRejectModal = document.getElementById("singleRejectModal");

    const showBulkError = (message) => {
        if (!(bulkError instanceof HTMLElement)) {
            return;
        }

        bulkError.textContent = message;
        bulkError.classList.remove("d-none");
    };

    const clearBulkError = () => {
        if (!(bulkError instanceof HTMLElement)) {
            return;
        }

        bulkError.textContent = "";
        bulkError.classList.add("d-none");
    };

    const getSelectedBulkIds = () =>
        bulkItems
            .filter((checkbox) => checkbox instanceof HTMLInputElement && checkbox.checked)
            .map((checkbox) => checkbox.value);

    const syncSelectAll = () => {
        if (!(selectAll instanceof HTMLInputElement) || bulkItems.length === 0) {
            return;
        }

        const checkedCount = getSelectedBulkIds().length;
        selectAll.checked = checkedCount > 0 && checkedCount === bulkItems.length;
        selectAll.indeterminate = checkedCount > 0 && checkedCount < bulkItems.length;
    };

    if (selectAll instanceof HTMLInputElement && bulkItems.length > 0) {
        selectAll.addEventListener("change", () => {
            bulkItems.forEach((checkbox) => {
                if (checkbox instanceof HTMLInputElement) {
                    checkbox.checked = selectAll.checked;
                }
            });

            clearBulkError();
            syncSelectAll();
        });

        bulkItems.forEach((checkbox) => {
            checkbox.addEventListener("change", () => {
                clearBulkError();
                syncSelectAll();
            });
        });

        syncSelectAll();
    }

    document.querySelectorAll("[data-bulk-submit]").forEach((button) => {
        button.addEventListener("click", (event) => {
            if (getSelectedBulkIds().length > 0) {
                clearBulkError();
                return;
            }

            event.preventDefault();
            showBulkError("Select at least one resource.");
        });
    });

    if (bulkRejectModal instanceof HTMLElement) {
        bulkRejectModal.addEventListener("show.bs.modal", () => {
            const selectedIds = getSelectedBulkIds();
            const container = document.querySelector("[data-bulk-reject-ids]");
            const emptyState = document.querySelector("[data-bulk-reject-empty]");
            const submitButton = document.querySelector("[data-bulk-reject-submit]");

            if (container instanceof HTMLElement) {
                container.innerHTML = "";
                selectedIds.forEach((id) => {
                    const input = document.createElement("input");
                    input.type = "hidden";
                    input.name = "ids";
                    input.value = id;
                    container.appendChild(input);
                });
            }

            const hasSelection = selectedIds.length > 0;
            if (emptyState instanceof HTMLElement) {
                emptyState.classList.toggle("d-none", hasSelection);
            }

            if (submitButton instanceof HTMLButtonElement) {
                submitButton.disabled = !hasSelection;
            }

            if (hasSelection) {
                clearBulkError();
            } else {
                showBulkError("Select at least one resource.");
            }
        });
    }

    document.querySelectorAll("[data-single-reject-trigger]").forEach((button) => {
        button.addEventListener("click", () => {
            const resourceId = button.getAttribute("data-resource-id");
            const resourceTitle = button.getAttribute("data-resource-title");
            const hiddenInput = singleRejectModal?.querySelector("[data-single-reject-id]");
            const titleTarget = singleRejectModal?.querySelector("[data-single-reject-title]");

            if (hiddenInput instanceof HTMLInputElement && resourceId) {
                hiddenInput.value = resourceId;
            }

            if (titleTarget instanceof HTMLElement) {
                titleTarget.textContent = resourceTitle ?? "this resource";
            }
        });
    });
}

function initConfirmationModal() {
    const modalElement = document.getElementById("actionConfirmModal");
    const messageElement = modalElement?.querySelector("[data-confirm-modal-message]");
    const titleElement = modalElement?.querySelector(".modal-title");
    const confirmButton = modalElement?.querySelector("[data-confirm-modal-submit]");

    if (!(modalElement instanceof HTMLElement) || !(confirmButton instanceof HTMLButtonElement)) {
        return;
    }

    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    let pendingForm = null;

    document.addEventListener("submit", (event) => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const message = form.dataset.confirmMessage;
        if (!message) {
            return;
        }

        event.preventDefault();
        pendingForm = form;

        if (titleElement instanceof HTMLElement) {
            titleElement.textContent = form.dataset.confirmTitle || "Confirm action";
        }

        if (messageElement instanceof HTMLElement) {
            messageElement.textContent = message;
        }

        confirmButton.textContent = form.dataset.confirmSubmitLabel || "Confirm";
        confirmButton.className = form.dataset.confirmButtonClass || "btn btn-danger";

        modal.show();
    });

    confirmButton.addEventListener("click", () => {
        if (!(pendingForm instanceof HTMLFormElement)) {
            return;
        }

        const formToSubmit = pendingForm;
        pendingForm = null;
        modal.hide();
        formToSubmit.submit();
    });

    modalElement.addEventListener("hidden.bs.modal", () => {
        pendingForm = null;
    });
}
