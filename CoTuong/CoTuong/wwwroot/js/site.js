// Phần dùng chung của mọi trang: gọi API, menu đăng nhập và hộp lời mời.
"use strict";

const CoTuong = (() => {
  const $ = id => document.getElementById(id);
  // sessionStorage: mỗi tab một tài khoản, tiện thử hai người chơi trên cùng máy
  const token = () => sessionStorage.getItem("token");

  function luuDangNhap(kq) {
    sessionStorage.setItem("token", kq.token);
    sessionStorage.setItem("ten", kq.tenHienThi);
  }

  function xoaDangNhap() {
    sessionStorage.removeItem("token");
    sessionStorage.removeItem("ten");
  }

  // Chỉ quay lại đường dẫn trong chính trang web này
  function trangTiepTheo() {
    const next = new URLSearchParams(location.search).get("next") || "";
    return /^\/(?![\/\\])/.test(next) ? next : "/phong";
  }

  function canDangNhap() {
    if (token()) return true;
    location.href = "/dang-nhap?next=" + encodeURIComponent(location.pathname + location.search);
    return false;
  }

  /** Trả về { ok, ma, du_lieu, loi }. Không bao giờ ném lỗi. */
  async function goi(duong, noiDung, phuongThuc) {
    const headers = {};
    if (token()) headers.Authorization = "Bearer " + token();
    if (noiDung !== undefined) headers["Content-Type"] = "application/json";
    try {
      const r = await fetch(duong, {
        method: phuongThuc || (noiDung === undefined ? "GET" : "POST"),
        headers,
        body: noiDung === undefined ? undefined : JSON.stringify(noiDung)
      });
      const chu = await r.text();
      let duLieu = null;
      try { duLieu = chu ? JSON.parse(chu) : null; } catch { /* trả lời không phải JSON */ }
      // Phiên hết hạn thì đăng nhập lại
      if (r.status === 401 && token() && !duong.startsWith("/api/tai-khoan/dang-")) {
        xoaDangNhap();
        canDangNhap();
      }
      return { ok: r.ok, ma: r.status, duLieu, loi: r.ok ? null : duLieu?.loi || "Có lỗi, hãy thử lại" };
    } catch {
      return { ok: false, ma: 0, duLieu: null, loi: "Không kết nối được máy chủ" };
    }
  }

  function taoKetNoi(duong) {
    return new signalR.HubConnectionBuilder()
      .withUrl(duong, { accessTokenFactory: token })
      .withAutomaticReconnect()
      .build();
  }

  function the(ten, lop, chu) {
    const e = document.createElement(ten);
    if (lop) e.className = lop;
    if (chu !== undefined) e.textContent = chu;
    return e;
  }

  function thongBao(chu, loai = "secondary", tuAn = 6000) {
    const e = the("div", `alert alert-${loai} shadow`, chu);
    $("hopLoiMoi").append(e);
    if (tuAn) setTimeout(() => e.remove(), tuAn);
    return e;
  }

  const daHien = new Set();

  function hienLoiMoi(m) {
    if (daHien.has(m.id)) return;
    daHien.add(m.id);
    const hop = thongBao(m.tenPhong === "Chơi tiếp ván tạm dừng"
      ? `${m.tuTen} mời bạn chơi tiếp ván tạm dừng`
      : `${m.tuTen} mời bạn vào phòng "${m.tenPhong}" (${m.maPhong})`, "warning", 0);
    const hang = the("div", "d-flex gap-2 mt-2");
    const dongY = the("button", "btn btn-sm btn-chinh", "Đồng ý");
    const tuChoi = the("button", "btn btn-sm btn-outline-secondary", "Từ chối");
    async function traLoi(y) {
      dongY.disabled = tuChoi.disabled = true;
      const r = await goi(`/api/loi-moi/${m.id}/tra-loi`, { dongY: y });
      hop.remove();
      if (!r.ok) thongBao(r.loi, "danger");
      else if (y) location.href = "/phong/" + encodeURIComponent(r.duLieu.maPhong);
    }
    dongY.onclick = () => traLoi(true);
    tuChoi.onclick = () => traLoi(false);
    hang.append(dongY, tuChoi);
    hop.append(hang);
  }

  async function ngheLoiMoi() {
    const sanh = taoKetNoi("/hub/sanh");
    sanh.on("LoiMoi", hienLoiMoi);
    sanh.on("TraLoiMoi", (ten, dongY) => thongBao(`${ten} đã ${dongY ? "đồng ý" : "từ chối"} lời mời`));
    const layDangCho = async () => (await goi("/api/loi-moi")).duLieu?.forEach(hienLoiMoi);
    sanh.onreconnected(layDangCho);
    try { await sanh.start(); } catch { return; }
    await layDangCho();
  }

  function veMenu() {
    const daVao = !!token();
    $("menuKhach").hidden = daVao;
    $("menuThanhVien").hidden = !daVao;
    $("menuTen").textContent = sessionStorage.getItem("ten") || "";
  }

  $("nutDangXuat").onclick = async () => {
    await goi("/api/tai-khoan/dang-xuat", {});
    xoaDangNhap();
    location.href = "/dang-nhap";
  };
  veMenu();
  if (token()) ngheLoiMoi();

  return { $, token, goi, the, thongBao, taoKetNoi, luuDangNhap, trangTiepTheo, canDangNhap };
})();
