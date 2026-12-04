(() => {
    const form = document.getElementById("permission-form");
    const alertBox = document.getElementById("permission-alert");
    form.addEventListener("submit", async event => {
        event.preventDefault();
        const button = form.querySelector('button[type="submit"]');
        button.disabled = true;
        try {
            const response = await fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            const result = response.headers.get("content-type")?.includes("application/json") ? await response.json() : null;
            if (!response.ok) {
                const message = response.status === 401 ? "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại."
                    : response.status === 403 ? "Bạn không có quyền thực hiện thao tác này."
                    : result?.message || "Không thể lưu quyền.";
                throw new Error(message);
            }
            showAlert(result.message, "success");
        } catch (error) {
            showAlert(error.message || "Không thể kết nối máy chủ.", "danger");
        } finally {
            button.disabled = false;
        }
    });

    function showAlert(message, type) {
        const alert = document.createElement("div");
        alert.className = `alert alert-${type}`;
        alert.setAttribute("role", "alert");
        alert.textContent = message;
        alertBox.replaceChildren(alert);
    }
})();
