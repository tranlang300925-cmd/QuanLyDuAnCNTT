// Chơi với máy: thiết lập ván, đi quân, chờ máy trả lời.
"use strict";

(() => {
    const { $, goi } = CoTuong;
    if (!CoTuong.canDangNhap()) return;

    const veBan = BanCo.tao($("ban"), bamO);
    let van = null, chon = null, goiY = [], nuocCuoi = null, suyNghi = false, nhanLuc = 0, daBao = false, dangHoi = false;

    function loi(chu) {
        // Đang trong ván thì hiện ngay cạnh bàn cờ
        const [hien, an] = van ? ["canhBao", "loi"] : ["loi", "canhBao"];
        $(hien).textContent = chu || "";
        $(hien).hidden = !chu;
        $(an).hidden = true;
    }

    const duong = () => "/api/van-may/" + encodeURIComponent(van.maVan);

    function hienThietLap() {
        van = null;
        history.replaceState(null, "", "/choi-voi-may");
        VanDau.dongHopKetQua();
        $("thietLap").hidden = false;
        $("tranDau").hidden = true;
        document.body.className = "nen-chung";
    }

    function nhan(moi) {
        van = moi;
        nhanLuc = Date.now();
        ve();
    }

    function gioCon(ben) {
        const tt = van.trangThai;
        const goc = ben === "Do" ? tt.gioDoMs : tt.gioDenMs;
        return goc - (!tt.ketThuc && tt.luot === ben ? Date.now() - nhanLuc : 0);
    }

    function veDongHo() {
        if (!van) return;
        const khongGioiHan = van.trangThai.gioDoMs == null;
        const may = van.pheCuaBan === "Do" ? "Den" : "Do";
        for (const [id, ben] of [["benTren", may], ["benDuoi", van.pheCuaBan]]) {
            const o = $(id).querySelector(".dong-ho");
            o.hidden = khongGioiHan;
            if (!khongGioiHan) o.textContent = VanDau.gio(gioCon(ben));
        }
        // Hết giờ thì hỏi máy chủ để chốt kết quả
        if (!khongGioiHan && !van.trangThai.ketThuc && !suyNghi && !dangHoi && gioCon(van.trangThai.luot) <= 0) capNhat();
    }

    async function capNhat() {
        dangHoi = true;
        const r = await goi(duong());
        if (r.ok) nhan(r.duLieu);
        setTimeout(() => dangHoi = false, 1000);
    }

    function ve() {
        const tt = van.trangThai;
        $("thietLap").hidden = true;
        $("tranDau").hidden = false;
        document.body.className = "nen-tran";
        const luotToi = !tt.ketThuc && !suyNghi && tt.luot === van.pheCuaBan;

        veBan({
            quan: tt.cacQuan, lat: van.pheCuaBan === "Den", chon, goiY, nuocCuoi,
            biChieu: tt.biChieu ? tt.luot : null, khoa: !luotToi
        });
        const may = van.pheCuaBan === "Do" ? "Den" : "Do";
        const tenMay = may === "Do" ? tt.tenDo : tt.tenDen;
        const tenToi = may === "Do" ? tt.tenDen : tt.tenDo;
        VanDau.veBen($("benTren"), { phe: may, ten: tenMay, laBan: false, toiLuot: !tt.ketThuc && !luotToi });
        VanDau.veBen($("benDuoi"), { phe: van.pheCuaBan, ten: tenToi, laBan: true, toiLuot: luotToi });
        veDongHo();

        $("trangThai").textContent = tt.ketThuc ? VanDau.ketQua(tt, van.pheCuaBan)
            : suyNghi ? "Máy đang suy nghĩ…"
            : "Tới lượt bạn" + (tt.biChieu ? " · Đang bị chiếu!" : "");
        $("dauHang").hidden = tt.ketThuc;
        $("dauHang").disabled = suyNghi;
        $("tamDung").hidden = tt.ketThuc;
        $("tamDung").disabled = suyNghi;
        $("veLichSu").hidden = tt.lyDoKetThuc !== "TamDung";
        $("vanMoi").hidden = !tt.ketThuc;

        if (tt.ketThuc && !daBao && tt.lyDoKetThuc !== "TamDung") {
            daBao = true;
            VanDau.moHopKetQua(tt, van.pheCuaBan);
        }
    }

    function dichQuan(cacQuan, tu, den) {
        const conLai = cacQuan.filter(q => q.hang !== den[0] || q.cot !== den[1]);
        return conLai.map(q => q.hang === tu[0] && q.cot === tu[1] ? { ...q, hang: den[0], cot: den[1] } : q);
    }

    const nghi = ms => new Promise(xong => setTimeout(xong, ms));

    async function bamO(h, c, q) {
        const tt = van.trangThai;
        if (tt.ketThuc || suyNghi || tt.luot !== van.pheCuaBan) return;
        loi("");

        if (q && q.phe === van.pheCuaBan) {
            if (chon && chon[0] === h && chon[1] === c) { chon = null; goiY = []; return ve(); }
            chon = [h, c];
            goiY = [];
            ve();
            const r = await goi(`${duong()}/nuoc-hop-le?hang=${h}&cot=${c}`);
            // Bỏ kết quả nếu người chơi đã chọn quân khác trong lúc chờ
            if (r.ok && chon && chon[0] === h && chon[1] === c) { goiY = r.duLieu.map(v => [v.hang, v.cot]); ve(); }
            return;
        }
        if (!chon) return;

        const [tuHang, tuCot] = chon;
        const truoc = { van, nuocCuoi, nhanLuc };
        const duKien = goiY.some(([gh, gc]) => gh === h && gc === c);
        chon = null;
        goiY = [];
        suyNghi = true;
        if (duKien) { // hiện nước của mình ngay, không đợi máy nghĩ xong
            nuocCuoi = [[tuHang, tuCot], [h, c]];
            van = { ...van, trangThai: { ...tt, cacQuan: dichQuan(tt.cacQuan, [tuHang, tuCot], [h, c]), biChieu: false,
                                          luot: van.pheCuaBan === "Do" ? "Den" : "Do",
                                          gioDoMs: tt.gioDoMs == null ? null : gioCon("Do"),
                                          gioDenMs: tt.gioDenMs == null ? null : gioCon("Den") } };
            nhanLuc = Date.now();
        }
        ve();

        const r = await goi(`${duong()}/nuoc-di`, { tuHang, tuCot, denHang: h, denCot: c });
        if (r.ok && !duKien) { // chưa diễn nước của mình thì diễn trước, rồi mới tới máy
            van = { ...van, trangThai: { ...van.trangThai, cacQuan: dichQuan(van.trangThai.cacQuan, [tuHang, tuCot], [h, c]) } };
            ve();
            await nghi(600);
        }
        if (r.ok && r.duLieu.nuocCuaBan.biChieu) { // cho thấy mình vừa chiếu rồi mới tới nước của máy
            const mayLa = van.pheCuaBan === "Do" ? "Den" : "Do";
            van = { ...van, trangThai: { ...van.trangThai, biChieu: true, luot: mayLa } };
            ve();
            veBan.chieuTuong();
            await nghi(1200);
        }
        suyNghi = false;
        if (!r.ok) {
            ({ van, nuocCuoi, nhanLuc } = truoc);
            loi(r.loi);
            return capNhat();
        }
        const m = r.duLieu.nuocCuaMay;
        nuocCuoi = m ? [[m.tuHang, m.tuCot], [m.denHang, m.denCot]] : [[tuHang, tuCot], [h, c]];
        nhan({ ...van, trangThai: r.duLieu.trangThai });
        if (m?.biChieu) veBan.chieuTuong();
    }

    $("formVan").onsubmit = async e => {
        e.preventDefault();
        loi("");
        const f = e.target.elements;
        $("batDau").disabled = true;
        $("batDau").textContent = "Đang tạo ván..."; // chọn bên Đen thì máy đi trước, có thể mất vài giây
        const r = await goi("/api/van-may", { doKho: f.doKho.value, phe: f.phe.value, thoiGianPhut: 2 });
        const moLai = () => { $("batDau").disabled = false; $("batDau").textContent = "Bắt đầu"; };
        if (!r.ok) { moLai(); return loi(r.loi); }
        chon = nuocCuoi = null;
        goiY = [];
        daBao = false;
        history.replaceState(null, "", "/choi-voi-may?van=" + encodeURIComponent(r.duLieu.maVan));
        const truoc = r.duLieu.truocKhiMayDi;
        if (truoc) { // máy đi trước: hiện thế cờ ban đầu rồi mới diễn nước của máy
            suyNghi = true;
            nhan({ ...r.duLieu, trangThai: truoc });
            veBan.batDau();
            await nghi(1400);
            suyNghi = false;
        }
        nhan(r.duLieu);
        if (!truoc) veBan.batDau();
        moLai();
    };

    $("tamDung").onclick = async () => {
        if (!confirm("Tạm dừng và lưu ván này để chơi tiếp sau?")) return;
        const r = await goi(`${duong()}/tam-dung`, {});
        if (r.ok) { chon = null; goiY = []; nhan(r.duLieu); }
        else loi(r.loi);
    };

    $("dauHang").onclick = async () => {
        if (!confirm("Đầu hàng ván này?")) return;
        const r = await goi(`${duong()}/dau-hang`, {});
        if (r.ok) nhan(r.duLieu);
        else loi(r.loi);
    };
    $("vanMoi").onclick = $("vanMoi2").onclick = hienThietLap;

    (async () => {
        const tiep = new URLSearchParams(location.search).get("tiep");
        if (tiep) { // chơi tiếp ván tạm dừng từ trang Lịch sử
            const r = await goi("/api/van-may/tiep-tuc/" + encodeURIComponent(tiep), {});
            if (!r.ok) { hienThietLap(); return loi(r.loi); }
            history.replaceState(null, "", "/choi-voi-may?van=" + encodeURIComponent(r.duLieu.maVan));
            return nhan(r.duLieu);
        }
        // Tải lại trang thì tiếp tục ván đang chơi
        const ma = new URLSearchParams(location.search).get("van");
        if (ma) {
            const r = await goi("/api/van-may/" + encodeURIComponent(ma));
            if (r.ok) return nhan(r.duLieu);
        }
        hienThietLap();
    })();

    setInterval(veDongHo, 250);
})();
