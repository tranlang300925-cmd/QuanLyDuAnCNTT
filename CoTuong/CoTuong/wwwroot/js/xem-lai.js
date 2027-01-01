// Xem lại một ván đã xong, chỉ xem: tua tới lui trên danh sách nước đi.
"use strict";

(() => {
    const { $, goi, the } = CoTuong;
    if (!CoTuong.canDangNhap()) return;

    const veBan = BanCo.tao($("ban"), () => { });
    const theCo = [], nuoc = [];
    let dang = 0, lat = false;

    const TEN = { Tuong: "Tướng", Si: "Sĩ", Tinh: "Tượng", Ma: "Mã", Xe: "Xe", Phao: "Pháo", Tot: "Tốt" };

    // Cách ghi cờ tướng quen thuộc, ví dụ "Pháo 2 bình 5": cột đánh số 1-9 từ bên phải của người đi
    function ghiNuoc(quan, q, n) {
        const laDo = q.phe === "Do", cot = c => laDo ? 9 - c : c + 1;
        const tienLen = laDo ? n.tuHang - n.denHang : n.denHang - n.tuHang;
        const cungCot = quan.find(x => x !== q && x.phe === q.phe && x.loai === q.loai && x.cot === q.cot);
        const ten = !cungCot ? `${TEN[q.loai]} ${cot(n.tuCot)}`
            : `${TEN[q.loai]} ${(laDo ? q.hang < cungCot.hang : q.hang > cungCot.hang) ? "trước" : "sau"}`;
        if (!tienLen) return `${ten} bình ${cot(n.denCot)}`;
        // Mã, Sĩ, Tượng đi chéo nên ghi cột đến, quân đi thẳng thì ghi số ô
        const so = n.tuCot === n.denCot ? Math.abs(tienLen) : cot(n.denCot);
        return `${ten} ${tienLen > 0 ? "tiến" : "thoái"} ${so}`;
    }

    // Thế cờ sau mỗi nước, theCo[0] là lúc bắt đầu
    function dungTheCo(banDau, cacNuoc) {
        let quan = banDau;
        theCo.push(quan);
        for (const n of cacNuoc) {
            const q = quan.find(q => q.hang === n.tuHang && q.cot === n.tuCot);
            const bi = quan.find(q => q.hang === n.denHang && q.cot === n.denCot);
            const ghi = ghiNuoc(quan, q, n);
            quan = quan.filter(x => x !== q && x !== bi).concat({ ...q, hang: n.denHang, cot: n.denCot });
            theCo.push(quan);
            nuoc.push({ ...n, ghi, an: bi?.loai });
        }
    }

    function den(viTri) {
        dang = Math.max(0, Math.min(nuoc.length, viTri));
        const n = nuoc[dang - 1];
        veBan({ quan: theCo[dang], lat, nuocCuoi: n ? [[n.tuHang, n.tuCot], [n.denHang, n.denCot]] : null, khoa: true });
        $("viTri").textContent = `(${dang}/${nuoc.length})`;
        $("veDau").disabled = $("lui").disabled = dang === 0;
        $("toi").disabled = $("denCuoi").disabled = dang === nuoc.length;

        const ds = $("dsNuoc");
        ds.querySelector("[aria-current]")?.removeAttribute("aria-current");
        const nut = ds.querySelectorAll("button")[dang - 1];
        if (nut) {
            nut.setAttribute("aria-current", "step");
            // Chỉ cuộn trong danh sách, không kéo cả trang
            ds.scrollTop += nut.getBoundingClientRect().top - ds.getBoundingClientRect().top - ds.clientHeight / 2;
        } else ds.scrollTop = 0;
    }

    function veDanhSach() {
        $("dsNuoc").replaceChildren(...nuoc.map((n, i) => {
            const nut = the("button", "nuoc-di " + n.phe);
            nut.type = "button";
            nut.append(
                the("span", "nuoc-di__so", `${i + 1}.`),
                the("span", "", `${VanDau.BEN[n.phe]}: ${n.ghi}` + (n.an ? `, ăn ${TEN[n.an]}` : "")));
            nut.onclick = () => den(i + 1);
            const li = the("li");
            li.append(nut);
            return li;
        }));
        $("khongNuoc").hidden = nuoc.length > 0;
    }

    $("veDau").onclick = () => den(0);
    $("lui").onclick = () => den(dang - 1);
    $("toi").onclick = () => den(dang + 1);
    $("denCuoi").onclick = () => den(nuoc.length);
    document.addEventListener("keydown", e => {
        const buoc = { ArrowLeft: -1, ArrowRight: 1, Home: -nuoc.length, End: nuoc.length }[e.key];
        if (buoc === undefined || !theCo.length) return;
        e.preventDefault();
        den(dang + buoc);
    });

    (async () => {
        const r = await goi("/api/lich-su/" + $("trangXemLai").dataset.ma);
        if (!r.ok) {
            $("loi").textContent = r.loi;
            $("loi").hidden = false;
            return;
        }
        const { van, cacQuanBanDau, cacNuocDi } = r.duLieu;
        lat = van.pheCuaBan === "Den";
        $("thongTin").textContent = `Bạn (${VanDau.BEN[van.pheCuaBan]}) – ${van.doiThu}`;
        const kq = { Thang: "Bạn thắng", Thua: "Bạn thua", Hoa: "Hòa" }[van.ketQua];
        $("ketQuaVan").textContent = `${kq} (${VanDau.LY_DO[van.lyDo] || van.lyDo}) · `
            + new Date(van.ketThucLuc).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" });
        dungTheCo(cacQuanBanDau, cacNuocDi);
        $("noiDung").hidden = false;
        veDanhSach();
        den(0);
    })();
})();
