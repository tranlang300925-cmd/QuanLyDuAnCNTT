// Trang lịch sử: ván đang tạm dừng và các ván đã xong.
"use strict";

(() => {
    const { $, goi, the } = CoTuong;
    if (!CoTuong.canDangNhap()) return;

    const KET_QUA = { Thang: ["Thắng", "success"], Thua: ["Thua", "danger"], Hoa: ["Hòa", "secondary"] };
    const ngay = luc => new Date(luc).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" });
    let trang = 1, lanTai = 0;

    function loi(chu) {
        $("loi").textContent = chu || "";
        $("loi").hidden = !chu;
    }

    function dong(van, luc, nhan, nut) {
        const li = the("li", "list-group-item dong-van");
        const chu = the("div", "dong-van__chu");
        const ten = the("strong", "d-block", van.loaiVan === "May" ? van.doiThu : "Đấu với " + van.doiThu);
        chu.append(ten, the("small", "text-secondary", `${ngay(luc)} · ${van.soNuoc} nước đi`));
        li.append(chu);
        if (nhan) li.append(nhan);
        li.append(nut);
        return li;
    }

    async function choiTiep(van, nut) {
        loi("");
        if (van.loaiVan === "May") {
            location.href = "/choi-voi-may?tiep=" + encodeURIComponent(van.maVan);
            return;
        }
        nut.disabled = true;
        const r = await goi(`/api/van-tam-dung/${van.maVan}/choi-tiep`, {});
        if (r.ok) location.href = "/phong/" + encodeURIComponent(r.duLieu.maPhong);
        else { nut.disabled = false; loi(r.loi); }
    }

    async function taiTamDung() {
        const r = await goi("/api/van-tam-dung");
        if (!r.ok) return loi(r.loi);
        $("trongTamDung").hidden = r.duLieu.length > 0;
        $("dsTamDung").replaceChildren(...r.duLieu.map(van => {
            const nut = the("button", "btn btn-chinh nut-van", "Chơi tiếp");
            nut.type = "button";
            nut.onclick = () => choiTiep(van, nut);
            return dong(van, van.tamDungLuc, null, nut);
        }));
    }

    async function taiLichSu() {
        const lan = ++lanTai;
        const loc = new URLSearchParams({ trang, ketQua: $("ketQua").value, loaiVan: $("loaiVan").value });
        const r = await goi("/api/lich-su?" + loc);
        if (lan !== lanTai) return; // người dùng đã đổi bộ lọc trong lúc chờ
        if (!r.ok) return loi(r.loi);
        const { cacVan, tongSoTrang } = r.duLieu;
        $("trongVan").hidden = cacVan.length > 0;
        $("dsVan").replaceChildren(...cacVan.map(van => {
            const [chu, mau] = KET_QUA[van.ketQua];
            const nut = the("a", "btn btn-outline-dark nut-van", "Xem lại");
            nut.href = "/lich-su/" + van.maVan;
            return dong(van, van.ketThucLuc, the("span", `badge text-bg-${mau}`, chu), nut);
        }));
        $("phanTrang").hidden = tongSoTrang <= 1;
        $("soTrang").textContent = `Trang ${trang}/${tongSoTrang}`;
        $("trangTruoc").disabled = trang <= 1;
        $("trangSau").disabled = trang >= tongSoTrang;
    }

    $("formLoc").onchange = () => { trang = 1; taiLichSu(); };
    $("formLoc").onsubmit = e => e.preventDefault();
    $("trangTruoc").onclick = () => { trang--; taiLichSu(); };
    $("trangSau").onclick = () => { trang++; taiLichSu(); };

    taiTamDung();
    taiLichSu();
})();
