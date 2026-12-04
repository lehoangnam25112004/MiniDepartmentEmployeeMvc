(() => {
    const root = document.querySelector("[data-admin-list-root]");
    const list = root.querySelector("[data-admin-list]");
    const searchForm = root.querySelector("[data-admin-search]");
    const searchInput = searchForm.querySelector('input[name="search"]');
    const alertBox = root.querySelector("[data-admin-alert]");
    const modalElement = root.querySelector("[data-admin-modal]");
    const modalContent = modalElement.querySelector(".modal-content");
    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    const headers = { "X-Requested-With": "XMLHttpRequest" };
    let listRequest = 0;
    let requestedState = currentState();

    function currentState() {
        const state = list.firstElementChild;
        return { search: state.dataset.currentSearch, page: state.dataset.currentPage };
    }

    function showAlert(message, type) {
        const alert = document.createElement("div");
        alert.className = `alert alert-${type}`;
        alert.setAttribute("role", "alert");
        alert.textContent = message;
        alertBox.replaceChildren(alert);
    }

    function errorMessage(response, fallback) {
        if (response.status === 401) return "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.";
        if (response.status === 403) return "Bạn không có quyền thực hiện thao tác này.";
        if (response.status === 404) return "Dữ liệu không còn tồn tại. Vui lòng tải lại danh sách.";
        return fallback;
    }

    async function refreshList(search, page) {
        const request = ++listRequest;
        requestedState = { search, page };
        try {
            const params = new URLSearchParams({ search, page });
            const response = await fetch(`${list.dataset.listUrl}?${params}`, { headers });
            if (!response.ok) throw new Error(errorMessage(response, "Không thể tải danh sách."));
            const html = await response.text();
            if (request !== listRequest) return;
            list.innerHTML = html;
            const state = currentState();
            requestedState = state;
            searchInput.value = state.search;
            const url = new URL(list.dataset.indexUrl, location.href);
            if (state.search) url.searchParams.set("search", state.search);
            if (state.page !== "1") url.searchParams.set("page", state.page);
            history.replaceState(null, "", url);
        } catch (error) {
            if (request !== listRequest) return;
            requestedState = currentState();
            throw error;
        }
    }

    function setupValidation() {
        const form = modalContent.querySelector("form[data-admin-form]");
        if (!form) return;
        $.validator.unobtrusive.parse(form);
        form.addEventListener("input", event => {
            const validator = $(form).data("validator");
            if (event.target.name && validator?.submitted[event.target.name]) $(event.target).valid();
        });
    }

    root.addEventListener("click", async event => {
        const button = event.target.closest("[data-admin-modal-url]");
        if (!button) return;
        button.disabled = true;
        try {
            const response = await fetch(button.dataset.adminModalUrl, { headers });
            if (!response.ok) throw new Error(errorMessage(response, "Không thể tải nội dung."));
            modalContent.innerHTML = await response.text();
            setupValidation();
            modal.show();
        } catch (error) {
            showAlert(error.message || "Không thể kết nối máy chủ.", "danger");
        } finally {
            button.disabled = false;
        }
    });

    searchForm.addEventListener("submit", async event => {
        event.preventDefault();
        try {
            await refreshList(searchInput.value, "1");
        } catch (error) {
            showAlert(error.message || "Không thể kết nối máy chủ.", "danger");
        }
    });

    list.addEventListener("click", async event => {
        const link = event.target.closest("a[data-page]");
        if (!link) return;
        event.preventDefault();
        try {
            await refreshList(requestedState.search, link.dataset.page);
        } catch (error) {
            showAlert(error.message || "Không thể kết nối máy chủ.", "danger");
        }
    });

    modalElement.addEventListener("submit", async event => {
        const form = event.target.closest("form[data-admin-form]");
        if (!form) return;
        event.preventDefault();
        if (!$(form).valid()) return;

        const submit = form.querySelector('button[type="submit"]');
        const errorBox = form.querySelector("[data-form-error]");
        submit.disabled = true;
        errorBox.classList.add("d-none");
        try {
            const response = await fetch(form.action, { method: "POST", body: new FormData(form), headers });
            if (response.status === 422) {
                modalContent.innerHTML = await response.text();
                setupValidation();
                return;
            }
            const result = response.headers.get("content-type")?.includes("application/json") ? await response.json() : null;
            if (!response.ok) throw new Error(errorMessage(response, result?.message || "Không thể lưu thay đổi."));

            modal.hide();
            showAlert(result.message, "success");
            const state = requestedState;
            try {
                await refreshList(state.search, state.page);
            } catch (error) {
                showAlert(`${result.message} ${error.message} Vui lòng tải lại trang.`, "warning");
            }
        } catch (error) {
            errorBox.textContent = error.message || "Không thể kết nối máy chủ.";
            errorBox.classList.remove("d-none");
        } finally {
            submit.disabled = false;
        }
    });
})();
