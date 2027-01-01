// Trang trong phòng: phòng chờ, rồi tự chuyển sang bàn cờ khi đủ hai người.
"use strict";

(() => {
    const { $, goi } = CoTuong;
    if (!CoTuong.canDangNhap()) return;

    const maPhong = $("trangPhong").dataset.ma.toUpperCase();
    const duong = encodeURIComponent(maPhong);
    const hub = CoTuong.taoKetNoi("/hub/van-co");
    const veBan = BanCo.tao($("ban"), bamO);

    let veCuaToi, phe, tt, chon = null, goiY = [], nuocCuoi = null, nhanLuc = 0, dangGui = false;
    let daBaoKetQua = false, doiThuDaRoi = false;

    function loi(chu) {
        $("loi").textContent = chu || "";
        $("loi").hidden = !chu;
    }

    function canhBao(chu) {
        $("canhBao").textContent = chu || "";
        $("canhBao").hidden = !chu;
    }

    function bao(chu) {
        $("bao").textContent = chu || "";
        $("bao").hidden = !chu;
    }

    function nhan(trangThai, baoChu) {
        tt = trangThai;
        nhanLuc = Date.now();
        if (baoChu !== undefined) bao(baoChu);
        ve();
    }

    const duHai = () => !!(tt.tenDo && tt.tenDen);
    const tenBen = p => (p === "Do" ? tt.tenDo : tt.tenDen) || "(đang chờ)";

    function veDongHo() {
        if (!tt || tt.gioDoMs == null) return;
        const troi = duHai() && !tt.ketThuc ? Date.now() - nhanLuc : 0;
        const tren = phe === "Do" ? "Den" : "Do";
        for (const [id, ben] of [["benTren", tren], ["benDuoi", phe]]) {
            const ms = (ben === "Do" ? tt.gioDoMs : tt.gioDenMs) - (tt.luot === ben ? troi : 0);
            $(id).querySelector(".dong-ho").textContent = VanDau.gio(ms);
        }
    }

    function ve() {
        $("phongCho").hidden = duHai() || tt.ketThuc;
        $("tranDau").hidden = !duHai();
        veTamDung();
        if (!duHai()) return;

        veBan({
            quan: tt.cacQuan, lat: phe === "Den", chon, goiY, nuocCuoi,
            biChieu: tt.biChieu ? tt.luot : null, khoa: tt.ketThuc
        });
        const tren = phe === "Do" ? "Den" : "Do";
        for (const [id, ben] of [["benTren", tren], ["benDuoi", phe]]) {
            VanDau.veBen($(id), { phe: ben, ten: tenBen(ben), laBan: ben === phe, toiLuot: !tt.ketThuc && tt.luot === ben });
        }
        veDongHo();

        $("trangThai").textContent = tt.ketThuc
            ? VanDau.ketQua(tt, phe)
            : (tt.luot === phe ? "Tới lượt bạn" : "Đang chờ đối thủ đi") + (tt.biChieu ? " · Đang bị chiếu!" : "");

        const duocHoi = !tt.ketThuc && tt.pheXinHoa && tt.pheXinHoa !== phe;
        $("dongY").hidden = $("tuChoi").hidden = !duocHoi;
        $("xinHoa").hidden = $("dauHang").hidden = tt.ketThuc;
        $("xinHoa").disabled = !!tt.pheXinHoa;
        veVanMoi();

        if (!tt.ketThuc) {
            daBaoKetQua = false;
            VanDau.dongHopKetQua();
        } else if (!daBaoKetQua && tt.lyDoKetThuc !== "TamDung") {
            daBaoKetQua = true;
            VanDau.moHopKetQua(tt, phe);
        }
    }

    // Nút tạm dừng và hộp hỏi khi đối phương đề nghị
    function veTamDung() {
        const daDung = tt.lyDoKetThuc === "TamDung";
        $("tamDung").hidden = !!tt.ketThuc;
        $("tamDung").disabled = !!tt.pheXinTamDung;
        $("veLichSu").hidden = !daDung;
        const hop = bootstrap.Modal.getOrCreateInstance($("hopTamDung"));
        const biHoi = duHai() && !tt.ketThuc && !!tt.pheXinTamDung && tt.pheXinTamDung !== phe;
        if (biHoi) hop.show();
        else hop.hide();
    }

    // Ai đang chờ ai chơi ván mới
    function veVanMoi() {
        const toiCho = tt.pheXinVanMoi === phe;
        const hoCho = !!tt.pheXinVanMoi && !toiCho;
        const chu = !tt.ketThuc ? ""
            : tt.lyDoKetThuc === "TamDung" ? "Ván đã được lưu, chơi tiếp ở trang Lịch sử"
            : doiThuDaRoi ? "Đối thủ đã rời phòng"
            : toiCho ? "Đang chờ đối thủ đồng ý chơi ván mới…"
            : hoCho ? `${tenBen(tt.pheXinVanMoi)} đang chờ bạn chơi ván mới!` : "";
        $("moiLai").textContent = chu;
        $("moiLai").hidden = !chu;
        if (tt.ketThuc) bao(chu);

        $("vanMoi").hidden = !tt.ketThuc || tt.lyDoKetThuc === "TamDung";
        for (const nut of [$("vanMoi"), $("vanMoi2")]) {
            nut.disabled = toiCho || doiThuDaRoi;
            nut.textContent = hoCho ? "Đồng ý chơi ván mới" : "Chơi ván mới";
        }
    }

    hub.on("XinTamDung", t => nhan(t, t.pheXinTamDung === phe ? "Đã gửi đề nghị tạm dừng" : ""));
    hub.on("TuChoiTamDung", t => nhan(t, "Đề nghị tạm dừng bị từ chối"));

    async function bamO(h, c, q) {
        loi("");
        if (tt.ketThuc || tt.luot !== phe || dangGui) return;
        if (q && q.phe === phe) {
            chon = chon && chon[0] === h && chon[1] === c ? null : [h, c];
            goiY = [];
            ve();
            if (!chon) return;
            const r = await goi(`/api/van-co/${duong}/nuoc-hop-le?maNguoiChoi=${encodeURIComponent(veCuaToi)}&hang=${h}&cot=${c}`);
            // Bỏ kết quả nếu người chơi đã chọn quân khác trong lúc chờ
            if (r.ok && chon && chon[0] === h && chon[1] === c) { goiY = r.duLieu.map(v => [v.hang, v.cot]); ve(); }
            return;
        }
        if (!chon) return;

        const [tuHang, tuCot] = chon;
        chon = null;
        goiY = [];
        dangGui = true;
        const r = await goi(`/api/van-co/${duong}/nuoc-di`, { maNguoiChoi: veCuaToi, tuHang, tuCot, denHang: h, denCot: c });
        dangGui = false;
        // Đi được thì bàn cờ tự cập nhật qua "NuocDiMoi"
        canhBao(r.ok ? "" : r.loi);
        ve();
    }

    async function vaoHub() {
        const kq = await hub.invoke("VaoPhong", maPhong, veCuaToi);
        phe = kq.phe;
        nuocCuoi = null;
        nhan(kq.trangThai);
        if (duHai() && !tt.ketThuc && tt.soNuoc === 0) veBan.batDau();
    }

    hub.on("NuocDiMoi", n => {
        if (!tt || n.soThuTu <= tt.soNuoc) return;
        tt.cacQuan = tt.cacQuan.filter(q => q.hang !== n.denHang || q.cot !== n.denCot);
        const q = tt.cacQuan.find(q => q.hang === n.tuHang && q.cot === n.tuCot);
        if (!q) return vaoHub(); // lệch trạng thái thì lấy lại từ đầu
        q.hang = n.denHang;
        q.cot = n.denCot;
        nuocCuoi = [[n.tuHang, n.tuCot], [n.denHang, n.denCot]];
        chon = null;
        goiY = [];
        canhBao("");
        nhan({ ...tt, luot: n.luotTiep, soNuoc: n.soThuTu, biChieu: n.biChieu, ketThuc: n.ketThuc, pheThang: n.pheThang,
               lyDoKetThuc: n.lyDoKetThuc, gioDoMs: n.gioDoMs, gioDenMs: n.gioDenMs, pheXinHoa: null,
               // đề nghị tạm dừng hết hiệu lực khi người được hỏi đi quân
               pheXinTamDung: tt.pheXinTamDung === n.luotTiep ? null : tt.pheXinTamDung }, "");
        if (n.biChieu) veBan.chieuTuong();
    });
    hub.on("NguoiChoiVao", t => { nhan(t, "Đối thủ đã vào, ván cờ bắt đầu"); veBan.batDau(); });
    hub.on("VanKetThuc", t => { chon = null; goiY = []; canhBao(""); nhan(t, ""); });
    hub.on("XinVanMoi", t => {
        nhan(t);
        // Mở lại bảng kết quả để người kia thấy đối thủ đang chờ mình
        if (t.pheXinVanMoi && t.pheXinVanMoi !== phe) VanDau.moHopKetQua(t, phe);
    });
    hub.on("XinHoa", t => nhan(t, t.pheXinHoa === phe ? "Đã gửi lời xin hòa" : "Đối thủ xin hòa"));
    hub.on("TuChoiHoa", t => nhan(t, "Lời xin hòa bị từ chối"));
    hub.on("VanMoi", t => { chon = nuocCuoi = null; goiY = []; canhBao(""); nhan(t, "Ván mới bắt đầu"); veBan.batDau(); });
    hub.on("NguoiChoiRoi", ten => { doiThuDaRoi = true; if (tt) ve(); bao(`${ten} đã rời phòng`); });
    hub.on("DoiThuMatKetNoi", (_, giay) => bao(`Đối thủ mất kết nối, chờ tối đa ${giay} giây`));
    hub.on("DoiThuVaoLai", () => bao("Đối thủ đã vào lại"));
    hub.on("PhongDaDong", () => loi("Phòng đã đóng vì bỏ trống quá lâu"));
    hub.onreconnected(vaoHub);

    async function gui(viec, them) {
        loi("");
        const r = await goi(`/api/van-co/${duong}/${viec}`, { maNguoiChoi: veCuaToi, ...them });
        if (!r.ok) loi(r.loi);
        return r;
    }

    $("dauHang").onclick = () => confirm("Đầu hàng ván này?") && gui("dau-hang");
    $("xinHoa").onclick = () => gui("xin-hoa");
    $("tamDung").onclick = () => gui("xin-tam-dung");
    $("dongYDung").onclick = () => gui("tra-loi-tam-dung", { dongY: true });
    $("tuChoiDung").onclick = () => gui("tra-loi-tam-dung", { dongY: false });
    $("dongY").onclick = () => gui("tra-loi-hoa", { dongY: true });
    $("tuChoi").onclick = () => gui("tra-loi-hoa", { dongY: false });
    $("vanMoi").onclick = $("vanMoi2").onclick = () => gui("van-moi"); // màn hình cập nhật qua hub

    $("saoChep").onclick = async () => {
        try {
            await navigator.clipboard.writeText(location.href);
            CoTuong.thongBao("Đã sao chép link mời", "success", 3000);
        } catch {
            prompt("Sao chép link này:", location.href);
        }
    };

    $("roi").onclick = async () => {
        if (duHai() && !tt.ketThuc && !confirm("Đang trong ván, rời phòng sẽ bị xử thua. Rời phòng?")) return;
        const r = await goi(`/api/phong/${duong}/roi`, {});
        if (r.ok) location.href = "/phong";
        else loi(r.loi);
    };

    $("formMoi").onsubmit = async e => {
        e.preventDefault();
        loi("");
        const r = await goi("/api/loi-moi", { maPhong, tenBan: $("tenBan").value });
        if (!r.ok) return loi(r.loi);
        CoTuong.thongBao(r.duLieu.thongBao, "success");
        e.target.reset();
    };

    (async () => {
        // Người mở link mời sẽ tự tham gia; người đã ở trong phòng nhận lại vé cũ
        const ve = await goi(`/api/phong/${duong}/tham-gia`, {});
        if (!ve.ok) return loi(ve.loi);
        veCuaToi = ve.duLieu.maNguoiChoi;
        $("roi").disabled = false;
        try {
            await hub.start();
            await vaoHub();
        } catch {
            loi("Không kết nối được thời gian thực, hãy tải lại trang");
        }
    })();

    setInterval(veDongHo, 250);
})();
