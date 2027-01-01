// Bàn cờ tướng dùng chung cho chơi hai người và chơi với máy. Chỉ vẽ và báo ô được bấm, luật nằm ở máy chủ.
"use strict";

const BanCo = (() => {
  const TEN = { Tuong: "Tướng", Si: "Sĩ", Tinh: "Tượng", Ma: "Mã", Xe: "Xe", Phao: "Pháo", Tot: "Tốt" };
  const O = 60, LE = 52, RONG = LE * 2 + O * 8, CAO = LE * 2 + O * 9;

  const anhQuan = (phe, loai) => `/images/quan/${phe}-${loai}.png?v=2`;

  function hinh(ten, thuocTinh = {}, chu) {
    const e = document.createElementNS("http://www.w3.org/2000/svg", ten);
    for (const [k, v] of Object.entries(thuocTinh)) e.setAttribute(k, v);
    if (chu !== undefined) e.textContent = chu;
    return e;
  }

  const x = c => LE + c * O, y = h => LE + h * O;

  function vach() {
    let d = "";
    for (let h = 0; h < 10; h++) d += `M${x(0)} ${y(h)}H${x(8)}`;
    for (let c = 0; c < 9; c++)
      d += c === 0 || c === 8 ? `M${x(c)} ${y(0)}V${y(9)}` : `M${x(c)} ${y(0)}V${y(4)}M${x(c)} ${y(5)}V${y(9)}`;
    for (const h of [0, 7]) d += `M${x(3)} ${y(h)}L${x(5)} ${y(h + 2)}M${x(5)} ${y(h)}L${x(3)} ${y(h + 2)}`;
    return d;
  }

  // Hoa văn vàng ở bốn góc khung, vẽ góc trên trái rồi lật sang ba góc còn lại
  const gocKhung = () => [[0, 0, 1, 1], [RONG, 0, -1, 1], [0, CAO, 1, -1], [RONG, CAO, -1, -1]].map(([gx, gy, sx, sy]) =>
    hinh("path", { class: "goc", transform: `translate(${gx} ${gy}) scale(${sx} ${sy})`,
      d: "M6 34V12Q6 6 12 6H34Q28 11 20 11Q17 17 11 20Q11 28 6 34ZM15 15Q22 14 25 19Q19 17 15 15ZM15 15Q14 22 19 25Q17 19 15 15Z" }));

  // Bốn góc đỏ quanh ô vừa đến, dấu chữ thập ở ô vừa rời
  const DAU_DEN = "M-31 -18V-31H-18M18 -31H31V-18M31 18V31H18M-18 31H-31V18";
  const DAU_DI = "M-15 -5H-5V-15M5 -15V-5H15M15 5H5V15M-5 15V5H-15";

  /** tao(phanTu, khiBam) trả về hàm ve({ quan, lat, chon, goiY, nuocCuoi, biChieu, khoa }). */
  function tao(khung, khiBam) {
    const svg = hinh("svg", { viewBox: `0 0 ${RONG} ${CAO}`, class: "ban-co", role: "group", "aria-label": "Bàn cờ tướng" });
    const chu = document.createElement("div");
    chu.className = "chu-chieu";
    chu.setAttribute("role", "status");
    khung.classList.add("khung-ban");
    khung.replaceChildren(svg, chu);

    let quanCu = null, hieuUng = null;
    const DI = 500, TONG = 850; // mili giây: quân đi tới, rồi quân bị ăn tan đi
    const itChuyenDong = matchMedia("(prefers-reduced-motion: reduce)");

    // So thế cờ cũ và mới để biết quân nào vừa đi, ăn quân nào
    function timNuocVuaDi(quan) {
      if (quanCu) {
        const khoa = q => `${q.hang}-${q.cot}`;
        const truoc = new Map(quanCu.map(q => [khoa(q), q]));
        const sau = new Set(quan.map(khoa));
        const moi = quan.filter(q => { const t = truoc.get(khoa(q)); return !t || t.loai !== q.loai || t.phe !== q.phe; });
        const mat = quanCu.filter(q => !sau.has(khoa(q)));
        if (moi.length === 1 && mat.length === 1 && moi[0].loai === mat[0].loai && moi[0].phe === mat[0].phe)
          hieuUng = { tu: mat[0], den: { ...moi[0] }, biAn: truoc.get(khoa(moi[0])), batDau: performance.now() };
        else if (moi.length || mat.length) hieuUng = null; // ván mới hoặc tải lại
      }
      quanCu = quan.map(q => ({ ...q })); // chép lại vì nơi gọi có sửa trực tiếp
    }

    // Vẽ lại giữa chừng thì hiệu ứng chạy tiếp từ chỗ đang dở
    function chay(phanTu, khung, thoiLuong, daChay) {
      phanTu.animate(khung, { duration: thoiLuong, easing: "ease-in-out", fill: "both" }).currentTime = daChay;
    }

    // Dòng chữ lớn bật ra giữa bàn cờ
    function baoLon(noiDung) {
      chu.textContent = noiDung;
      const dong = !itChuyenDong.matches;
      const o = (tiLe, mo, offset) => ({ transform: `translate(-50%, -50%) scale(${dong ? tiLe : 1})`, opacity: mo, offset });
      chu.getAnimations().forEach(a => a.cancel());
      chu.animate([o(.3, 0, 0), o(1.18, 1, .14), o(1, 1, .24), o(1.08, 1, .45), o(1, 1, .6), o(1, 1, .85), o(1.1, 0, 1)],
        { duration: 1700, easing: "ease-out" }).onfinish = () => chu.textContent = "";
    }
    ve.chieuTuong = () => baoLon("CHIẾU TƯỚNG!");
    ve.batDau = () => baoLon("BẮT ĐẦU!");

    return ve;

    function ve({ quan, lat = false, chon = null, goiY = [], nuocCuoi = null, biChieu = null, khoa = false }) {
      const dangChon = svg.contains(document.activeElement) ? document.activeElement.dataset.o : null;
      // Bên Đen thì xoay bàn để quân mình nằm dưới
      const dh = h => lat ? 9 - h : h, dc = c => lat ? 8 - c : c;

      svg.classList.toggle("khoa", khoa);
      svg.replaceChildren(
        hinh("image", { href: "/images/go-toi.jpg", width: RONG, height: CAO, preserveAspectRatio: "none" }),
        hinh("rect", { class: "vien-ngoai", x: 2, y: 2, width: RONG - 4, height: CAO - 4, rx: 6 }),
        hinh("image", { href: "/images/go-sang.jpg", x: 18, y: 18, width: RONG - 36, height: CAO - 36, preserveAspectRatio: "none" }),
        hinh("rect", { class: "vien-trong", x: 18, y: 18, width: RONG - 36, height: CAO - 36 }),
        hinh("rect", { class: "vach vach--ngoai", x: x(0) - 7, y: y(0) - 7, width: O * 8 + 14, height: O * 9 + 14 }),
        ...gocKhung(),
        hinh("path", { class: "vach", d: vach() }),
        hinh("text", { class: "song", x: x(2), y: y(4.5) + 8, "text-anchor": "middle" }, "SỞ HÀ"),
        hinh("text", { class: "song", x: x(6), y: y(4.5) + 8, "text-anchor": "middle" }, "HÁN GIỚI")
      );

      for (const [h, c] of nuocCuoi || []) {
        const den = quan.some(q => q.hang === h && q.cot === c);
        svg.append(hinh("path", { class: "nuoc-cuoi", d: den ? DAU_DEN : DAU_DI, transform: `translate(${x(dc(c))} ${y(dh(h))})` }));
      }

      timNuocVuaDi(quan);
      const daChay = hieuUng ? performance.now() - hieuUng.batDau : 0;
      const dang = hieuUng && daChay < TONG && !itChuyenDong.matches ? hieuUng : null;
      const cho = q => `translate(${x(dc(q.cot))}px, ${y(dh(q.hang))}px)`;

      function veQuan(q) {
        const lop = ["quan", q.phe];
        if (chon && chon[0] === q.hang && chon[1] === q.cot) lop.push("chon");
        if (biChieu === q.phe && q.loai === "Tuong") lop.push("bi-chieu");
        const g = hinh("g", { class: lop.join(" "), transform: `translate(${x(dc(q.cot))} ${y(dh(q.hang))})` });
        g.append(
          hinh("image", { href: anhQuan(q.phe, q.loai), x: -29, y: -29, width: 58, height: 58 }),
          hinh("circle", { class: "vien", r: 29 }));
        svg.append(g);
        return g;
      }

      const laQuanDi = q => dang && q.hang === dang.den.hang && q.cot === dang.den.cot;
      for (const q of quan) if (!laQuanDi(q)) veQuan(q);

      if (dang) {
        const { tu, den, biAn } = dang;
        if (biAn) { // quân bị ăn đứng yên tới khi quân kia đến rồi mới bật ra
          chay(veQuan(biAn), [
            { transform: `${cho(den)} scale(1)`, opacity: 1 },
            { transform: `${cho(den)} scale(1)`, opacity: 1, offset: DI / TONG },
            { transform: `${cho(den)} scale(1.7) rotate(40deg)`, opacity: 0 }
          ], TONG, daChay);
        }
        const giua = `translate(${(x(dc(tu.cot)) + x(dc(den.cot))) / 2}px, ${(y(dh(tu.hang)) + y(dh(den.hang))) / 2}px)`;
        chay(veQuan(quan.find(laQuanDi)), [
          { transform: `${cho(tu)} scale(1)` },
          { transform: `${giua} scale(1.25)` },
          { transform: `${cho(den)} scale(1)` }
        ], DI, daChay);
        if (biAn) {
          const no = hinh("circle", { class: "no", r: 29 });
          svg.append(no);
          chay(no, [
            { transform: `${cho(den)} scale(.6)`, opacity: 0 },
            { transform: `${cho(den)} scale(1)`, opacity: 1, offset: DI / TONG },
            { transform: `${cho(den)} scale(2)`, opacity: 0 }
          ], TONG, daChay);
        }
      }

      // Ô trống: chấm sáng. Ô có quân địch: vòng sáng quanh quân đó
      for (const [h, c] of goiY) {
        const an = quan.some(q => q.hang === h && q.cot === c);
        svg.append(hinh("circle", { class: an ? "goi-y goi-y--an" : "goi-y", cx: x(dc(c)), cy: y(dh(h)), r: an ? 29 : 11 }));
      }

      // Lớp nhận bấm nằm trên cùng, mỗi giao điểm một ô, dùng được cả bàn phím
      for (let h = 0; h < 10; h++) {
        for (let c = 0; c < 9; c++) {
          const q = quan.find(q => q.hang === h && q.cot === c);
          const nhan = q ? `${TEN[q.loai]} ${q.phe === "Do" ? "đỏ" : "đen"}` : "ô trống";
          const o = hinh("rect", {
            class: "o-bam", x: x(dc(c)) - O / 2, y: y(dh(h)) - O / 2, width: O, height: O,
            tabindex: khoa ? -1 : 0, role: "button", "aria-label": `${nhan}, hàng ${h} cột ${c}`, "data-o": `${h}-${c}`
          });
          o.addEventListener("click", () => khiBam(h, c, q));
          o.addEventListener("keydown", e => {
            if (e.key === "Enter" || e.key === " ") { e.preventDefault(); khiBam(h, c, q); }
          });
          o.append(hinh("title", {}, nhan));
          svg.append(o);
        }
      }
      if (dangChon) svg.querySelector(`[data-o="${dangChon}"]`)?.focus();
    }
  }

  return { tao, anhQuan };
})();

// Đồng hồ và lời báo kết quả dùng chung
const VanDau = (() => {
  const BEN = { Do: "Đỏ", Den: "Đen" };
  const LY_DO = {
    ChieuBi: "chiếu bí", HetNuocDi: "hết nước đi", HetGio: "hết giờ", DauHang: "đầu hàng",
    HoaThoaThuan: "hai bên đồng ý hòa", MatKetNoi: "mất kết nối quá lâu", AnTuong: "Tướng bị ăn", TamDung: "tạm dừng"
  };

  function gio(ms) {
    const s = Math.max(0, Math.ceil(ms / 1000));
    return Math.floor(s / 60) + ":" + String(s % 60).padStart(2, "0");
  }

  function ketQua(tt, pheCuaBan) {
    if (tt.lyDoKetThuc === "TamDung") return "Ván đã tạm dừng";
    const dau = !tt.pheThang ? "Hòa" : tt.pheThang === pheCuaBan ? "Bạn thắng" : "Bạn thua";
    return `${dau} (${LY_DO[tt.lyDoKetThuc] || tt.lyDoKetThuc})`;
  }

  /** Điền một dòng trong bảng người chơi. */
  function veBen(dong, { phe, ten, laBan, toiLuot }) {
    dong.querySelector("img").src = BanCo.anhQuan(phe, "Tuong");
    dong.querySelector(".bang-van__ten").textContent = ten;
    dong.querySelector(".bang-van__phe").textContent = `Quân ${BEN[phe]}`;
    dong.querySelector(".bang-van__ban").hidden = !laBan;
    dong.querySelector(".bang-van__luot").hidden = !toiLuot;
    dong.classList.toggle("toi-luot", toiLuot);
  }

  let henHop = 0;

  function moHopKetQua(tt, pheCuaBan) {
    const lop = !tt.pheThang ? "hoa" : tt.pheThang === pheCuaBan ? "thang" : "thua";
    document.getElementById("ketQuaNoiDung").className = "modal-content ket-qua ket-qua--" + lop;
    document.getElementById("chuKetQua").textContent = { thang: "BẠN THẮNG RỒI!", thua: "BẠN THUA RỒI", hoa: "HÒA CỜ" }[lop];
    document.getElementById("lyDoKetQua").textContent = `Lý do: ${LY_DO[tt.lyDoKetThuc] || tt.lyDoKetThuc}`;
    clearTimeout(henHop); // đợi quân đi xong mới che bàn cờ
    henHop = setTimeout(() => bootstrap.Modal.getOrCreateInstance(document.getElementById("hopKetQua")).show(), 900);
  }

  function dongHopKetQua() {
    clearTimeout(henHop);
    bootstrap.Modal.getInstance(document.getElementById("hopKetQua"))?.hide();
  }

  return { BEN, LY_DO, gio, ketQua, veBen, moHopKetQua, dongHopKetQua };
})();
