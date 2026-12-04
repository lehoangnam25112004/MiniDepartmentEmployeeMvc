(() => {
    const list = document.getElementById("employee-list");
    const searchForm = document.getElementById("employee-search");
    const searchInput = document.getElementById("employee-search-input");
    const alertBox = document.getElementById("employee-alert");
    const modalElement = document.getElementById("employee-modal");
    const modalContent = modalElement.querySelector(".modal-content");
    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    const headers = { "X-Requested-With": "XMLHttpRequest" };
    let listRequest = 0;
    let requestedState = currentState();

    function errorMessage(response, fallback) {
        if (response.status === 401) return "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.";
        if (response.status === 403) return "Bạn không có quyền thực hiện thao tác này.";
        return fallback;
    }

    function showAlert(message, type) {
        const alert = document.createElement("div");
        alert.className = `alert alert-${type}`;
        alert.setAttribute("role", "alert");
        alert.textContent = message;
        alertBox.replaceChildren(alert);
    }

    function currentState() {
        const state = list.firstElementChild;
        return { search: state.dataset.currentSearch, page: state.dataset.currentPage };
    }

    async function refreshList(search, page) {
        const request = ++listRequest;
        requestedState = { search, page };
        const params = new URLSearchParams({ search, page });
        try {
            const response = await fetch(`${list.dataset.listUrl}?${params}`, { headers });
            if (!response.ok) throw new Error(errorMessage(response, "Không thể tải danh sách nhân viên."));
            const html = await response.text();
            if (request !== listRequest) return;
            list.innerHTML = html;
            const state = currentState();
            requestedState = state;
            searchInput.value = state.search;
            const url = new URL(list.dataset.indexUrl, window.location.href);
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
        const form = modalContent.querySelector("form[data-employee-form]");
        if (form) {
            $.validator.unobtrusive.parse(form);
            const revalidate = event => {
                const validator = $(form).data("validator");
                if (event.target.name && validator?.submitted[event.target.name]) {
                    $(event.target).valid();
                }
            };
            form.addEventListener("input", revalidate);
            form.addEventListener("change", revalidate);
        }
    }

    document.addEventListener("click", async event => {
        const button = event.target.closest("[data-modal-url]");
        if (!button) return;
        button.disabled = true;
        try {
            const response = await fetch(button.dataset.modalUrl, { headers });
            if (!response.ok) throw new Error(errorMessage(response, response.status === 404
                ? "Nhân viên không còn tồn tại. Vui lòng tải lại danh sách."
                : "Không thể tải nội dung. Vui lòng thử lại."));
            modalContent.innerHTML = await response.text();
            setupValidation();
            modal.show();
        } catch (error) {
            showAlert(error.message, "danger");
        } finally {
            button.disabled = false;
        }
    });

    searchForm.addEventListener("submit", async event => {
        event.preventDefault();
        try {
            await refreshList(searchInput.value, "1");
        } catch (error) {
            showAlert(error.message, "danger");
        }
    });

    list.addEventListener("click", async event => {
        const link = event.target.closest("a[data-page]");
        if (!link) return;
        event.preventDefault();
        try {
            await refreshList(requestedState.search, link.dataset.page);
        } catch (error) {
            showAlert(error.message, "danger");
        }
    });

    modalElement.addEventListener("submit", async event => {
        const form = event.target.closest("form[data-employee-form]");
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
            const result = response.headers.get("content-type")?.includes("application/json")
                ? await response.json() : null;
            if (!response.ok) throw new Error(errorMessage(response, result?.message || "Không thể lưu thay đổi. Vui lòng thử lại."));

            modal.hide();
            showAlert(result.message, "success");
            const state = requestedState;
            try {
                await refreshList(state.search, state.page);
            } catch (error) {
                showAlert(`${result.message} ${error.message} Vui lòng tải lại trang.`, "warning");
            }
        } catch (error) {
            errorBox.textContent = error.message || "Không thể kết nối máy chủ. Vui lòng thử lại.";
            errorBox.classList.remove("d-none");
        } finally {
            submit.disabled = false;
        }
    });
})();
