// Biểu mẫu tài khoản: lỗi hiện ngay dưới từng ô, nút bật/tắt hiện mật khẩu.
"use strict";

const BieuMau = (() => {
  const LUAT = {
    email: v => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v) ? "" : "Email không đúng định dạng",
    ten: v => v.trim().length >= 3 && v.trim().length <= 20 ? "" : "Tên hiển thị phải dài từ 3 đến 20 ký tự",
    matKhau: v => v.length >= 8 && /\p{L}/u.test(v) && /\d/.test(v) ? "" : "Mật khẩu ít nhất 8 ký tự, có cả chữ và số",
    batBuoc: v => v ? "" : "Không được bỏ trống",
    nhapLai: (v, o) => v && v === o.form.querySelector(`[name="${o.dataset.khop}"]`).value ? "" : "Mật khẩu nhập lại không khớp"
  };

  function baoLoi(o, chu) {
    o.classList.toggle("is-invalid", !!chu);
    o.setAttribute("aria-invalid", !!chu);
    o.closest(".o-nhap").querySelector(".invalid-feedback").textContent = chu;
  }

  function kiemTra(o) {
    const chu = LUAT[o.dataset.luat](o.value, o);
    baoLoi(o, chu);
    return !chu;
  }

  /** Gắn kiểm tra vào form; chỉ gọi gui(giaTri) khi mọi ô hợp lệ. */
  function gan(form, gui) {
    const cacO = [...form.querySelectorAll("[data-luat]")];
    const chung = form.querySelector(".loi-chung");
    const nut = form.querySelector("[type=submit]");
    cacO.forEach(o => o.addEventListener("input", () => { if (o.classList.contains("is-invalid")) kiemTra(o); }));
    form.querySelectorAll("[data-hien]").forEach(b => b.onclick = () => {
      const o = form.querySelector(`[name="${b.dataset.hien}"]`);
      o.type = o.type === "password" ? "text" : "password";
      b.textContent = o.type === "password" ? "Hiện" : "Ẩn";
    });
    form.addEventListener("submit", async e => {
      e.preventDefault();
      chung.hidden = true;
      if (cacO.map(kiemTra).includes(false)) {
        form.querySelector(".is-invalid")?.focus();
        return;
      }
      nut.disabled = true;
      await gui(Object.fromEntries(new FormData(form)));
      nut.disabled = false;
    });
    return {
      /** Lỗi máy chủ trả về: đưa xuống đúng ô nếu biết, không thì hiện trên form. */
      loi(chu) {
        const ten = /^Email/.test(chu) ? "email" : /^Tên/.test(chu) ? "tenHienThi" : /^Mật khẩu/.test(chu) ? "matKhau" : null;
        const o = ten && form.querySelector(`[name="${ten}"]`);
        if (o) { baoLoi(o, chu); o.focus(); }
        else { chung.textContent = chu; chung.className = "loi-chung alert alert-danger"; chung.hidden = false; }
      },
      xong(chu) { chung.textContent = chu; chung.className = "loi-chung alert alert-success"; chung.hidden = false; }
    };
  }

  return { gan };
})();
