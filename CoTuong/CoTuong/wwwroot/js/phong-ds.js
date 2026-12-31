// Danh sách phòng ở trang chủ và trang phòng chơi. Trang phòng chơi có thêm ô tạo phòng, nhập mã.
"use strict";

(() => {
    const { $, goi, the } = CoTuong;
    const coBieuMau = !!$("formTao"); // trang chủ chỉ có danh sách
    if (!CoTuong.token()) {
        if (coBieuMau) return CoTuong.canDangNhap();
        const moi = the("a", null, "Đăng nhập");
        moi.href = "/dang-nhap?next=%2F";
        $("trong").replaceChildren(moi, " để xem các phòng đang mở.");
        return;
    }

    let cuaToi = null; // phòng mình đang ở, khi đó không tạo hay vào phòng khác

    const moPhong = ma => location.href = "/phong/" + encodeURIComponent(ma);

    function loi(chu) {
        if (!coBieuMau) { if (chu) CoTuong.thongBao(chu, "danger"); return; }
        $("loi").textContent = chu || "";
        $("loi").hidden = !chu;
        if (chu) $("loi").scrollIntoView({ block: "nearest" });
    }

    async function tai() {
        const [ds, toi] = await Promise.all([goi("/api/phong"), goi("/api/phong/cua-toi")]);
        if (!ds.ok) return loi(ds.loi);
        cuaToi = toi.ok ? toi.duLieu : null;

        if (coBieuMau) {
            $("dangOPhong").hidden = !cuaToi;
            if (cuaToi) {
                $("dangOPhongChu").textContent = `Bạn đang ở phòng "${cuaToi.tenPhong}" (${cuaToi.maPhong}).`;
                $("quayLai").href = "/phong/" + encodeURIComponent(cuaToi.maPhong);
            }
            for (const o of $("formTao").elements) o.disabled = !!cuaToi;
            for (const o of $("formMa").elements) o.disabled = !!cuaToi;
        }

        const phong = ds.duLieu.filter(p => p.trangThai !== "DaKetThuc");
        $("trong").textContent = phong.length ? "" : "Chưa có phòng nào đang chờ.";
        $("trong").hidden = phong.length > 0;
        $("danhSach").replaceChildren(...phong.map(p => {
            const dong = the("li", "list-group-item d-flex align-items-center gap-2 px-0");
            const chu = the("div", "me-auto");
            const trucTuyen = the("span", "cham-online" + (p.dangOnline ? "" : " cham-online--tat"));
            trucTuyen.setAttribute("aria-hidden", "true");
            const ten = the("div", "fw-semibold d-flex align-items-center gap-2");
            ten.append(trucTuyen, the("span", null, p.tenPhong),
                the("small", p.dangOnline ? "text-success" : "text-muted", p.dangOnline ? "Đang online" : "Vắng mặt"));
            const day = p.trangThai === "DangChoi";
            chu.append(
                ten,
                the("small", "text-muted d-block", `Mã ${p.maPhong} · Chủ phòng: ${p.chuPhong} · ${p.thoiGianGiay < 60 ? p.thoiGianGiay + " giây" : p.thoiGianGiay / 60 + " phút"} mỗi bên`),
                the("small", "text-muted", day ? `Đang chơi: ${p.tenDo} (Đỏ) – ${p.tenDen} (Đen)` : "Đang chờ đối thủ"));
            const laCuaToi = cuaToi?.maPhong === p.maPhong;
            const nut = the("button", "btn btn-sm text-nowrap " + (day && !laCuaToi ? "btn-secondary" : "btn-chinh"),
                laCuaToi ? "Quay lại" : day ? "Phòng đã đầy" : "Vào phòng");
            nut.type = "button";
            nut.disabled = !laCuaToi && (day || !!cuaToi);
            nut.onclick = () => moPhong(p.maPhong);
            dong.append(chu, nut);
            return dong;
        }));
    }

    tai();
    setInterval(() => document.hidden || tai(), 4000); // danh sách tự cập nhật
    if (!coBieuMau) return;

    $("formTao").onsubmit = async e => {
        e.preventDefault();
        loi("");
        const f = e.target.elements;
        const r = await goi("/api/phong", {
            tenPhong: f.tenPhong.value, riengTu: f.riengTu.checked,
            thoiGianGiay: Number(f.thoiGianGiay.value), mauQuan: f.mauQuan.value
        });
        r.ok ? moPhong(r.duLieu.maPhong) : loi(r.loi);
    };

    $("formMa").onsubmit = async e => {
        e.preventDefault();
        loi("");
        const ma = $("ma").value.trim().toUpperCase();
        const r = await goi(`/api/phong/${encodeURIComponent(ma)}/tham-gia`, {});
        r.ok ? moPhong(r.duLieu.maPhong) : loi(r.loi);
    };

    $("roi").onclick = async () => {
        if (cuaToi.trangThai === "DangChoi" && !confirm("Đang trong ván, rời phòng sẽ bị xử thua. Rời phòng?")) return;
        const r = await goi(`/api/phong/${encodeURIComponent(cuaToi.maPhong)}/roi`, {});
        loi(r.loi);
        tai();
    };
})();
