(() => {
    const table = document.getElementById("import-table");
    const upload = document.getElementById("import-upload");
    const alertBox = document.getElementById("import-alert");
    const template = document.getElementById("import-template");
    const file = document.getElementById("import-file");

    function showAlert(message, type) {
        const alert = document.createElement("div");
        alert.className = `alert alert-${type}`;
        alert.setAttribute("role", "alert");
        alert.textContent = message;
        alertBox.replaceChildren(alert);
    }

    template.addEventListener("click", () => {
        if (!table.value) {
            showAlert("Vui lòng chọn bảng dữ liệu.", "warning");
            return;
        }
        const url = new URL(template.dataset.templateUrl, location.href);
        url.searchParams.set("table", table.value);
        location.href = url;
    });

    upload.addEventListener("submit", event => {
        if (file.files[0]?.size > 2 * 1024 * 1024) {
            event.preventDefault();
            showAlert("File không được vượt quá 2 MB.", "danger");
        }
    });

    const preview = document.getElementById("preview-table");
    if (preview) {
        const rows = [...preview.querySelectorAll("tbody tr")];
        const search = document.getElementById("preview-search");
        const previous = document.getElementById("preview-previous");
        const next = document.getElementById("preview-next");
        const pageLabel = document.getElementById("preview-page");
        let page = 1;
        function render() {
            const query = search.value.trim().toLocaleLowerCase();
            const matching = rows.filter(row => row.textContent.toLocaleLowerCase().includes(query));
            const pages = Math.max(1, Math.ceil(matching.length / 25));
            page = Math.min(page, pages);
            rows.forEach(row => row.hidden = true);
            matching.slice((page - 1) * 25, page * 25).forEach(row => row.hidden = false);
            pageLabel.textContent = `Trang ${page} / ${pages} (${matching.length} dòng)`;
            previous.disabled = page === 1;
            next.disabled = page === pages;
        }
        search.addEventListener("input", () => { page = 1; render(); });
        previous.addEventListener("click", () => { page--; render(); });
        next.addEventListener("click", () => { page++; render(); });
        render();
    }

    const form = document.getElementById("import-confirm");
    if (!form) return;
    const modalElement = document.getElementById("import-modal");
    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    const errorBox = document.getElementById("import-confirm-error");
    const confirmButton = form.querySelector('button[type="submit"]');
    const reviewButton = document.getElementById("import-review");
    reviewButton.addEventListener("click", () => {
        const mode = form.querySelector('input[name="mode"]:checked');
        if (!mode) {
            showAlert("Vui lòng chọn Ghi bổ sung hoặc Ghi đè.", "warning");
            return;
        }
        document.getElementById("import-confirm-description").textContent = mode.value === "Overwrite"
            ? `Thay toàn bộ dữ liệu bảng ${form.dataset.table} bằng ${form.dataset.count} dòng đã xem trước?`
            : `Ghi bổ sung ${form.dataset.count} dòng đã xem trước vào bảng ${form.dataset.table}?`;
        modal.show();
    });
    form.addEventListener("submit", async event => {
        event.preventDefault();
        confirmButton.disabled = true;
        errorBox.classList.add("d-none");
        let outcomeUnknown = false;
        try {
            const response = await fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            const result = response.headers.get("content-type")?.includes("application/json") ? await response.json() : null;
            if (!response.ok) {
                outcomeUnknown = response.status >= 500;
                const message = response.status === 401 ? "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại."
                    : response.status === 403 ? "Bạn không có quyền thực hiện thao tác này."
                    : result?.message || "Không thể import. Vui lòng tải lại file.";
                throw new Error(message);
            }
            modal.hide();
            reviewButton.disabled = true;
            document.getElementById("preview-status").textContent = "Đã ghi dữ liệu vào DB.";
            showAlert(result.message, "success");
        } catch (error) {
            outcomeUnknown ||= error instanceof TypeError;
            if (outcomeUnknown) document.getElementById("preview-status").textContent = "Không rõ kết quả; hãy kiểm tra dữ liệu.";
            errorBox.textContent = outcomeUnknown
                ? "Không rõ kết quả import. Hãy kiểm tra dữ liệu trước khi tải lại file và thử lại."
                : `${error.message || "Không thể import."} Vui lòng tải lại file trước khi thử lại.`;
            errorBox.classList.remove("d-none");
            reviewButton.disabled = true;
        }
    });
})();
