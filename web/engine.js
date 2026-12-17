// NotfallSIM – Browser-Prototyp: JavaScript-Port der Mock-Physiologie und Simulationslogik.
// Quelle der Wahrheit bleibt der C#-Code in Assets/NotfallSIM/Scripts. Dieser Port wird mit
// web/compare_with_csharp.sh gegen die C#-Version abgeglichen. Keine Abhängigkeiten, läuft in Node und im Browser.
(function (root) {
  "use strict";

  // ---------------------------------------------------------------- ShockTables (Core/ShockTables.cs)
  const LossPoints = [0.0, 0.15, 0.30, 0.40, 0.50, 0.58];
  const T = {
    Textbook: { hr: [75, 98, 118, 138, 150, 110], sbp: [120, 120, 112, 88, 70, 50], dbp: [78, 84, 82, 62, 45, 30], rr: [14, 18, 26, 34, 40, 40] },
    Registry: { hr: [84, 88, 92, 96, 97, 90], sbp: [135, 129, 119, 105, 92, 70], dbp: [80, 78, 74, 66, 56, 42], rr: [15, 17, 20, 24, 28, 30] },
  };
  const EtCo2 = [38, 37, 33, 27, 20, 14];
  const SpO2Air = [97, 97, 96, 95, 92, 88];
  const BaseExcess = [0, -2, -6, -10, -14, -18];
  const Lactate = [1.0, 1.8, 3.2, 4.8, 6.8, 9.0];

  function interp(x, points, table) {
    if (x <= points[0]) return table[0];
    for (let i = 1; i < points.length; i++) {
      if (x <= points[i]) {
        const t = (x - points[i - 1]) / (points[i] - points[i - 1]);
        return table[i - 1] + t * (table[i] - table[i - 1]);
      }
    }
    return table[table.length - 1];
  }
  const loss = (x, table) => interp(x, LossPoints, table);
  const Shock = {
    hr: (m, f) => loss(f, T[m].hr), sbp: (m, f) => loss(f, T[m].sbp),
    dbp: (m, f) => loss(f, T[m].dbp), rr: (m, f) => loss(f, T[m].rr),
    be: (f) => loss(f, BaseExcess), lactate: (f) => loss(f, Lactate),
  };

  // C# Math.Round rundet halbe Werte zur geraden Zahl; für identische GCS-Werte nachgebildet.
  function roundHalfEven(x) {
    const r = Math.round(x);
    return Math.abs(x % 1) === 0.5 && r % 2 !== 0 ? r - 1 : r;
  }

  // Einfacher, reproduzierbarer Zufallsgenerator (mulberry32). Folgen weichen von C# System.Random ab.
  function rng(seed) {
    let a = seed >>> 0;
    return function () {
      a = (a + 0x6D2B79F5) >>> 0;
      let t = a;
      t = Math.imul(t ^ (t >>> 15), t | 1);
      t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
  }

  // ---------------------------------------------------------------- BloodGas (Core/BloodGas.cs)
  const SatPoints = [50, 60, 70, 80, 85, 90, 94, 96, 97, 98];
  const Po2Values = [27, 32, 37, 45, 50, 60, 75, 85, 95, 105];
  const BloodGas = {
    hco3: (be) => Math.max(4, 24 + be),
    paco2: (hco3, intubated, airway, tension) => intubated ? 38 : Math.min(40, 1.5 * hco3 + 8) + 15 * airway + 6 * tension,
    ph: (hco3, paco2) => 6.1 + Math.log10(hco3 / (0.03 * paco2)),
    pao2: (spo2, oxygen, intubated) => spo2 >= 96 && intubated ? 250 : spo2 >= 96 && oxygen ? 140 : interp(spo2, SatPoints, Po2Values),
    potassium: (ph) => 4.0 + Math.max(0, 7.40 - ph) * 6,
    calcium: (transfused) => Math.max(0.75, 1.20 - 0.0002 * transfused),
    glucose: (f) => 110 + 150 * f,
  };
  const dec = (x, n) => x.toFixed(n).replace(".", ",");
  /** Strukturierte BGA-Werte fürs UI und der gleiche Text wie BloodGas.Report in C#. */
  function bloodGasValues(v) {
    // [Bezeichnung, Anzeigewert, Einheit, außerhalb des Referenzbereichs]
    const out = (x, lo, hi) => x < lo || x > hi;
    return [
      ["pH", dec(v.ph, 2), "", out(v.ph, 7.35, 7.45)], ["pCO₂", dec(v.paco2, 0), "mmHg", out(v.paco2, 35, 45)],
      ["pO₂", dec(v.pao2, 0), "mmHg", out(v.pao2, 80, 500)], ["SaO₂", dec(v.spo2, 0), "%", out(v.spo2, 94, 100)],
      ["HCO₃⁻", dec(v.hco3, 1), "mmol/L", out(v.hco3, 22, 26)], ["BE", (v.be >= 0 ? "+" : "") + dec(v.be, 1), "mmol/L", out(v.be, -2, 2)],
      ["Laktat", dec(v.lactate, 1), "mmol/L", out(v.lactate, 0, 2)], ["Hb", dec(v.hb, 1), "g/dL", out(v.hb, 12, 17.5)],
      ["K⁺", dec(v.potassium, 1), "mmol/L", out(v.potassium, 3.5, 5.0)], ["Ca²⁺", dec(v.calcium, 2), "mmol/L", out(v.calcium, 1.15, 1.30)],
      ["Glukose", dec(v.glucose, 0), "mg/dL", out(v.glucose, 70, 140)],
    ];
  }
  const inr = (f) => 1 + (1 / Math.max(0.05, f) - 1) / 2;
  function coagValues(v) {
    return [["Quick", dec(100 * v.factors, 0), "%", v.factors < 0.7], ["INR", dec(inr(v.factors), 1), "", inr(v.factors) > 1.2],
      ["Fibrinogen", dec(v.fib, 1), "g/L", v.fib < 1.5]];
  }
  function coagReport(v) {
    return `Quick ${dec(100 * v.factors, 0)} % · INR ${dec(inr(v.factors), 1)} · Fibrinogen ${dec(v.fib, 1)} g/L ` +
      "(Labor misst bei 37 °C — Hypothermie und Azidose bremsen die Gerinnung zusätzlich)";
  }
  // ---------------------------------------------------------------- Patientenmonitor (Core/PatientMonitorLogic.cs)
  const NIBP_MEASURE_S = 25, NIBP_INTERVALS = [60, 150, 300, 0];
  class NibpCycle {
    constructor() { this.interval = 150; this.measuring = false; this.failed = false; this.sys = this.dia = this.map = 0; this.measuredAt = -1; this.start = 0; this.next = 0; }
    get hasReading() { return this.measuredAt >= 0; }
    update(v) {
      const t = v.time;
      if (!this.measuring && this.interval > 0 && t >= this.next) this.startNow(t);
      if (this.measuring && t >= this.start + NIBP_MEASURE_S) {
        this.measuring = false; this.measuredAt = t;
        this.failed = v.arrest || v.sbp < 40;
        if (!this.failed) { this.sys = v.sbp; this.dia = v.dbp; this.map = v.map; }
        this.next = this.interval > 0 ? this.start + Math.max(this.interval, NIBP_MEASURE_S) : Infinity;
      }
    }
    startNow(t) { if (this.measuring) return; this.measuring = true; this.start = t; }
    cycleInterval(t) {
      const i = NIBP_INTERVALS.indexOf(this.interval);
      this.interval = NIBP_INTERVALS[(i + 1) % NIBP_INTERVALS.length];
      this.next = this.interval > 0 ? Math.max(t, (this.hasReading ? this.measuredAt - NIBP_MEASURE_S : t) + this.interval) : Infinity;
    }
    static label(s) { return s <= 0 ? "manuell" : `${String(Math.round(s / 6) / 10).replace(".", ",")} min`; }
  }
  const ALARM_LIMITS = { hrLow: 50, hrHigh: 120, hrExtremeLow: 40, hrExtremeHigh: 150, sysLow: 90, sysHigh: 160, sysExtremeLow: 70, mapLow: 65,
    spo2Low: 90, spo2ExtremeLow: 85, rrLow: 8, rrHigh: 30, apnea: 4, etco2Low: 25, etco2High: 50, tempLow: 35, tempHigh: 38.5 };
  const spo2Valid = (v) => !v.arrest && v.sbp >= 50;
  function perfusionIndex(v) {
    if (!spo2Valid(v)) return 0;
    const amp = Math.max(0, Math.min(1, (v.sbp - 40) / 80)), vaso = Math.max(0.15, 1 - 2 * v.loss);
    return Math.round(4 * amp * vaso * 10) / 10;
  }
  /** Alarme mit Priorität 3 (hoch), 2 (mittel), 1 (niedrig), höchste zuerst. */
  function monitorAlarms(v, nibp, L = ALARM_LIMITS) {
    const a = [], add = (parameter, text, priority) => a.push({ parameter, text, priority });
    if (v.arrest) { add("HF", v.pea ? "PEA – KEIN PULS" : "ASYSTOLIE", 3); return a; }
    const hr = Math.round(v.hr);
    if (hr < L.hrExtremeLow) add("HF", `BRADYKARDIE ${hr}`, 3);
    else if (hr > L.hrExtremeHigh) add("HF", `TACHYKARDIE ${hr}`, 3);
    else if (hr < L.hrLow) add("HF", `HF ${hr} < ${L.hrLow}`, 2);
    else if (hr > L.hrHigh) add("HF", `HF ${hr} > ${L.hrHigh}`, 2);
    if (!spo2Valid(v)) add("SpO2", "SpO2 kein Pulssignal", 2);
    else {
      const s = Math.round(v.spo2);
      if (s < L.spo2ExtremeLow) add("SpO2", `DESATURATION ${s}`, 3);
      else if (s < L.spo2Low) add("SpO2", `SpO2 ${s} < ${L.spo2Low}`, 2);
    }
    const rr = Math.round(v.rr);
    if (!v.intubated && rr < L.apnea) add("AF", "APNOE", 3);
    else if (rr < L.rrLow) add("AF", `AF ${rr} < ${L.rrLow}`, 2);
    else if (rr > L.rrHigh) add("AF", `AF ${rr} > ${L.rrHigh}`, 2);
    const co2 = Math.round(v.etco2);
    if (co2 < L.etco2Low) add("etCO2", `etCO2 ${co2} < ${L.etco2Low}`, 2);
    else if (co2 > L.etco2High) add("etCO2", `etCO2 ${co2} > ${L.etco2High}`, 2);
    if (nibp && nibp.hasReading) {
      if (nibp.failed) add("NIBP", "NIBP Messung fehlgeschlagen", 2);
      else {
        const sys = Math.round(nibp.sys);
        if (sys < L.sysExtremeLow) add("NIBP", `NIBP SYS ${sys}`, 3);
        else if (sys < L.sysLow) add("NIBP", `NIBP sys ${sys} < ${L.sysLow}`, 2);
        else if (sys > L.sysHigh) add("NIBP", `NIBP sys ${sys} > ${L.sysHigh}`, 2);
        else if (nibp.map < L.mapLow) add("NIBP", `NIBP MAD ${Math.round(nibp.map)} < ${L.mapLow}`, 2);
      }
    }
    if (v.temp > 0 && v.temp < L.tempLow) add("Temp", `Temp ${de1(v.temp)} < ${L.tempLow}`, 1);
    else if (v.temp > L.tempHigh) add("Temp", `Temp ${de1(v.temp)} > ${de1(L.tempHigh)}`, 1);
    return a.sort((x, y) => y.priority - x.priority);
  }

  // Wie DoseSpec in Data/DataModels.cs
  const doseUsual = (d, x) => (x === 0 && d.min === 0) || (x >= d.usualMin - 1e-9 && x <= d.usualMax + 1e-9);
  const doseClamp = (d, x) => Math.max(d.min, Math.min(d.max, Math.round(x / d.step) * d.step));
  function formatDose(d, x, weight) {
    const n = (v) => (Math.abs(v - Math.round(v)) < 1e-9 ? String(Math.round(v)) : String(Number(v.toFixed(3)))).replace(".", ",");
    let s = `${n(x)} ${d.unit}`;
    if (d.perKg && weight > 0) s += ` (${n(Math.round(x * weight))} ${d.absoluteUnit})`;
    return s;
  }
  function bloodGasReport(v) {
    return `pH ${dec(v.ph, 2)} · pCO2 ${dec(v.paco2, 0)} mmHg · pO2 ${dec(v.pao2, 0)} mmHg · SaO2 ${dec(v.spo2, 0)} % · ` +
      `HCO3 ${dec(v.hco3, 1)} mmol/L · BE ${v.be >= 0 ? "+" : ""}${dec(v.be, 1)} mmol/L · Laktat ${dec(v.lactate, 1)} mmol/L · ` +
      `Hb ${dec(v.hb, 1)} g/dL · K ${dec(v.potassium, 1)} mmol/L · Ca++ ${dec(v.calcium, 2)} mmol/L · Glukose ${dec(v.glucose, 0)} mg/dL`;
  }

  // ---------------------------------------------------------------- Mock-Engine (Engines/MockPhysiologyEngine.cs)
  const C = {
    ArrestThreshold: 0.60,
    Retention: { BalancedCrystalloid: 0.3, Saline: 0.3, Blood: 1.0, Plasma: 1.0 },
    // Letale Trias (MockPhysiologyEngine.cs)
    BodyHeatCapacity: 2.98,
    FluidThermal: { BalancedCrystalloid: [20, 4.18, 1.0], Saline: [20, 4.18, 1.0], Blood: [4, 3.6, 1.06], Plasma: [4, 3.9, 1.03] },
    FluidWarmerTemp: 38, ExposureCooling: 0.5, AnesthesiaCoolingFactor: 2, ActiveWarming: 0.5,
    FibNormal: 2.5, FibConcentrate_g: 2, LysisPerMinAt40: 0.02,
    CoagDiffuseGain: 1.0, CoagArterialGain: 0.3, CoagClotMin: 0.5, CoagClotLost: 0.3, CalciumPerGram: 0.2,
    Drugs: { Fentanyl: [-0.10, -0.33, -8, 0.3, 20, 40], Ketamin: [0.10, -0.29, 12, 0, 10, 20], Propofol: [-0.20, -0.67, -5, 0.6, 5, 15] },
    TpMaxHrAdd: 30, TpMaxRrAdd: 12, TpMaxSpO2Drop: 25, TpMaxEtCo2Drop: 6,
    TpHypotensionOnset: 0.6, TpMaxSbpDrop: 50, TpLevelAfterNeedle: 0.15, TpRateAfterNeedle: 0.2,
    // Herzbeutel (wie Mock): P = 2 · (exp(V/60) − 1) mmHg, Tamponadegrad = P / 25
    PeriP0: 2, PeriV0: 60, PeriArrest: 25, TamOnset: 0.25, TamMaxSbpDrop: 80, TamDbpShare: 0.4, TamMaxHrAdd: 40, TamMaxRrAdd: 8,
    TamMaxEtCo2Drop: 12, TamMaxSpO2Drop: 4, PericardiocentesisShare: 0.7, ThoracotomyRoscProbability: 0.5,
    TbiPoints: [0.0, 0.3, 0.5, 0.7, 0.85, 1.0], TbiGcs: [15, 14, 11, 8, 5, 3], ShockGcs: [15, 15, 15, 14, 12, 9],
    TbiAnisocoriaLevel: 0.7, TbiCushingLevel: 0.8, TbiSecondaryInsultFactor: 2.0,
    TbiOsmotherapyReduction: 0.15, TbiLevelAfterSurgery: 0.4,
    AirwayMaxSpO2Drop: 15, AirwayMaxEtCo2Rise: 10, TpFactorWhenVentilated: 3.0,
    VasopressorSbpRise: 20, VasopressorDbpRise: 12,
    // Blutungsphysik wie MockPhysiologyEngine.cs (Malbrain 2016, Sondeen 2003; Bildungszeit/Restfluss Annahmen)
    IapBaseline: 7, AbdominalCompliance: 400, RebleedMap: 64, ClotFormation_s: 300, ClotFlowFactor: 0.1,
    // Hydrostatik und Lagerung wie MockPhysiologyEngine.cs
    HydroPerM: 1060 * 9.81 / 133.322, VenousPressure: 7, HipLevel: 0.530, ShoulderLevel: 0.818, HeartLevel: 0.72,
  };
  const Sites = {
    Extremity: [(0.285 + 0.039) / 2, "legR"], RightThigh: [(0.530 + 0.285) / 2, "legR"], LeftThigh: [(0.530 + 0.285) / 2, "legL"],
    LeftArm: [(0.630 + 0.485) / 2, "armL"], RightArm: [(0.630 + 0.485) / 2, "armR"],
    Pelvis: [0.53, "trunk"], Abdomen: [0.62, "trunk"], Liver: [0.66, "trunk"], Spleen: [0.66, "trunk"],
    RightLeg: [(0.285 + 0.039) / 2, "legR"], LeftLeg: [(0.285 + 0.039) / 2, "legL"],
    RightThighArtery: [(0.530 + 0.285) / 2, "legR"], LeftThighArtery: [(0.530 + 0.285) / 2, "legL"],
    RightUpperArmArtery: [(0.818 + 0.630) / 2, "armR"], LeftUpperArmArtery: [(0.818 + 0.630) / 2, "armL"],
    RightPoplitealArtery: [0.285, "legR"], LeftPoplitealArtery: [0.285, "legL"],
    RightChest: [0.72, "trunk"], LeftChest: [0.72, "trunk"],
    Pericardium: [0.72, "trunk"], RightKidney: [0.62, "trunk"], LeftKidney: [0.62, "trunk"],
    LeftChestVessel: [0.75, "trunk"], RightChestVessel: [0.75, "trunk"], AbdominalVessels: [0.58, "trunk"],
    RightNeck: [0.87, "trunk"], LeftNeck: [0.87, "trunk"],
  };
  const Positions = {
    flach: [0, 0, 0, 0, 0, 0], beine_hoch: [0, 45, 45, 0, 0, 150], bein_rechts_hoch: [0, 45, 0, 0, 0, 75],
    oberkoerper_30: [30, 0, 0, 0, 0, 0], arm_links_hoch: [0, 0, 0, 0, 90, 0],
  };
  function siteHeight(level, limb, pos, H) {
    const rad = Math.PI / 180, trunk = pos[0] * rad;
    const heart = (C.HeartLevel - C.HipLevel) * H * Math.sin(trunk);
    let h;
    if (limb === "legR") h = (C.HipLevel - level) * H * Math.sin(pos[1] * rad);
    else if (limb === "legL") h = (C.HipLevel - level) * H * Math.sin(pos[2] * rad);
    else if (limb === "armR" || limb === "armL") {
      const arm = (limb === "armR" ? pos[3] : pos[4]) * rad;
      h = (C.ShoulderLevel - C.HipLevel) * H * Math.sin(trunk) + (C.ShoulderLevel - level) * H * Math.sin(arm - trunk);
    } else h = (level - C.HipLevel) * H * Math.sin(trunk);
    return h - heart;
  }
  function spaceOf(c) {
    if (c === "Spleen" || c === "Liver" || c === "Abdomen" || c === "AbdominalVessels") return "Peritoneum";
    if (c === "LeftChestVessel") return "LeftChest";
    if (c === "RightChestVessel") return "RightChest";
    if (c === "Extremity" || c === "LeftArm" || c === "RightArm" || c === "RightThighArtery" || c === "LeftThighArtery"
        || c === "RightUpperArmArtery" || c === "LeftUpperArmArtery" || c === "RightPoplitealArtery" || c === "LeftPoplitealArtery"
        || c === "RightNeck" || c === "LeftNeck") return "";
    return c;
  }
  const pericardialPressure = (v) => v <= 0 ? 0 : C.PeriP0 * (Math.exp(v / C.PeriV0) - 1);
  const canClot = (l) => l === "transection" || l === "parenchymal" || l === "venous";

  const clamp01 = (x) => Math.max(0, Math.min(1, x));
  const dose = (iv) => (iv.doseFactor != null ? iv.doseFactor : 1);
  const pressorEffect = (f) => (f <= 0 ? 0 : 2 * f / (1 + f));
  const durationFactor = (f) => Math.max(0.5, 1 + Math.log(Math.max(1e-6, f)));
  function drugLevel(d, t, f = 1) {
    const g = durationFactor(f), t1 = d[4] * g, t2 = d[5] * g;
    return t < 0 ? 0 : t <= t1 ? 1 : t >= t2 ? 0 : 1 - (t - t1) / (t2 - t1);
  }
  function coagulation(factors, fibRel, temp, ph, ica) {
    const cf = clamp01((factors - 0.2) / 0.3);
    const cfib = clamp01((fibRel * C.FibNormal - 0.8) / 0.7);
    const t = Math.max(0.3, Math.min(1, 1 - 0.075 * Math.max(0, 35 - temp)));
    const p = Math.max(0.2, Math.min(1, 1 - (7.35 - ph) / 0.35 * 0.6));
    const ca = Math.max(0.5, Math.min(1, 0.5 + 0.5 * (ica - 0.6) / 0.4));
    return Math.min(cf, cfib) * t * p * ca;
  }
  // ---------------------------------------------------------------- Körperbau (Core/BodyComposition.cs)
  const Body = {
    bmi: (w, hcm) => { const h = hcm > 40 ? hcm / 100 : 1.8; return w / (h * h); },
    bodyFat: (bmi, age, male) => Math.max(3, Math.min(65, 1.2 * bmi + 0.23 * age - 10.8 * (male ? 1 : 0) - 5.4)),
    leanWeight: (w, bmi, male) => (male ? 9270 * w / (6680 + 216 * bmi) : 9270 * w / (8780 + 244 * bmi)),
    idealWeight: (hcm, male) => Math.max(30, (male ? 50 : 45.5) + 0.91 * (hcm - 152.4)),
    bsa: (w, hcm) => Math.sqrt(Math.max(1, hcm) * Math.max(1, w) / 3600),
    bloodVolume: (w, bmi, male) => w * (male ? 70 : 65) * Math.sqrt(22 / Math.max(22, bmi)),
    coolingFactor(w, hcm) {
      w = w > 0 ? w : 75; hcm = hcm > 40 ? hcm : 180;
      return Body.bsa(w, hcm) / Body.bsa(75, 180) * (75 / w);
    },
    leanDoseFactor: (bmi, male) => (male ? (6680 + 216 * bmi) / (6680 + 216 * 22) : (8780 + 244 * bmi) / (8780 + 244 * 22)),
    chestWall: (bmi, aal) => Math.max(15, aal ? -29.35 + 2.231 * bmi : -7.8 + 1.926 * bmi),
    chestWallSd: 9,
    normalCdf(x) {
      const z = Math.abs(x) / Math.sqrt(2), t = 1 / (1 + 0.3275911 * z);
      const erf = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.exp(-z * z);
      return x >= 0 ? 0.5 * (1 + erf) : 0.5 * (1 - erf);
    },
    needleReach: (bmi, aal, len) => Body.normalCdf((len * 10 - Body.chestWall(bmi, aal)) / Body.chestWallSd),
    intubationFirstPass: (bmi) => (bmi < 25 ? 0.709 : bmi < 30 ? 0.664 : 0.593),
    venousAccessFailure(bmi) { const o = 0.18 / 0.82 * (bmi >= 30 ? 1.98 : bmi < 18.5 ? 2.24 : 1); return o / (1 + o); },
    efastMiss: (bmi) => 1 / (1 + Math.exp(-(Math.log(0.1 / 0.9) + Math.log(1.0565) * (bmi - 25)))),
    apneaTimeTo90(bmi) {
      if (bmi <= 24) return 364;
      if (bmi <= 31) return 364 + (247 - 364) * (bmi - 24) / 7;
      if (bmi <= 45) return 247 + (163 - 247) * (bmi - 31) / 14;
      return 163;
    },
    weightForBmi: (bmi, hcm) => { const h = hcm > 40 ? hcm / 100 : 1.8; return Math.round(bmi * h * h); },
    describe(w, hcm, age, male) {
      const bmi = Body.bmi(w, hcm);
      const cls = bmi < 18.5 ? "Untergewicht" : bmi < 25 ? "Normalgewicht" : bmi < 30 ? "Übergewicht"
        : bmi < 35 ? "Adipositas Grad I" : bmi < 40 ? "Adipositas Grad II" : "Adipositas Grad III";
      return `BMI ${Math.round(bmi)} (${cls}), Körperfett ca. ${Math.round(Body.bodyFat(bmi, age, male))} %`;
    },
  };
  const isMale = (p) => String(p.sex).toLowerCase() !== "female";
  const LeanDosedDrugs = new Set(["Fentanyl", "Propofol", "Ketamin"]);
  const NeedleDefaultLength = 5;
  const NEEDS_ACCESS = new Set(["FluidInfusion", "Medication", "Vasopressor"]), ACCESS_ATTEMPT = 60, IO_SUCCESS = 0.91;
  const IntubationAttempt = 40, IntubationMaxAttempts = 3, NoPreoxygenationFactor = 0.2;
  // Kinder (ATLS): Blutdruck normal bis 30 % Verlust, Hypotonie ab 45 % — wie BodyVariants.PediatricPressureLoss
  function pediatricPressureLoss(f) {
    if (f <= 0) return 0;
    if (f <= 0.30) return f * 0.5;
    if (f <= 0.45) return 0.15 + (f - 0.30) / 0.15 * 0.25;
    if (f <= 0.58) return 0.40 + (f - 0.45) / 0.13 * 0.18;
    return f;
  }
  function bloodVolume(p) { return p.bloodVolumePerKg_mL > 0 ? p.bloodVolumePerKg_mL * p.weight_kg : Body.bloodVolume(p.weight_kg, Body.bmi(p.weight_kg, p.height_cm), isMale(p)); }

  class MockEngine {
    constructor(seed, mode) {
      this.mode = mode === "Registry" ? "Registry" : "Textbook";
      this.random = rng(seed == null ? Math.floor(Math.random() * 2 ** 31) : seed);
    }
    get name() { return this.mode === "Registry" ? "Mock (Realitätsmodus)" : "Mock (Lehrbuchmodus)"; }
    uniform(min, max) { return min + this.random() * (max - min); }

    initialize(patient) {
      this.baselineVolume = this.volume = bloodVolume(patient);
      this.time = 0;
      this.bleeds = {}; this.tension = {}; this.brain = {}; this.infusions = [];
      this.oxygen = this.arrest = this.intubated = false; this.pressor = 0;
      this.periRemoved = 0; this.periOpen = false; this.arrestTamponade = false;
      this.apneaStart = this.apneaEnd = -1; this.apneaT90 = 364; this.lastIntubationAttempts = 0;
      this.position = Positions.flach; this.positionId = "flach";
      this.drugs = []; this.warming = this.fluidWarmer = this.txa = false;
      this.weight = patient.weight_kg > 0 ? patient.weight_kg : 75;
      this.bleedScale = patient.bleedRateScale > 0 ? patient.bleedRateScale : 1;
      // Altersphysiologie (BodyVariants.SetPhysiology in C#): neutral = 1 bzw. false
      this.hrScale = patient.vitalHrScale > 0 ? patient.vitalHrScale : 1;
      this.sbpScale = patient.vitalSbpScale > 0 ? patient.vitalSbpScale : 1;
      this.rrScale = patient.vitalRrScale > 0 ? patient.vitalRrScale : 1;
      this.hrAgeResponse = patient.hrResponseScale > 0 ? patient.hrResponseScale : 1;
      this.pedComp = !!patient.pediatricCompensation;
      this.temp = patient.initialTemperature_C > 0 ? patient.initialTemperature_C : 36.5;
      this.factors = 1; this.fib = 1; this.calciumGiven = 0;
      this.height = patient.height_cm > 40 ? patient.height_cm / 100 : 1.8;
      this.male = isMale(patient);
      this.bmi = Body.bmi(this.weight, this.height * 100);
      this.coolingFactor = Body.coolingFactor(this.weight, this.height * 100);
      this.hrBaseOffset = 0; this.hrResponse = 1; this.sbpOffset = 0;
      if (this.mode === "Registry") {
        this.hrBaseOffset = this.uniform(-12, 12);
        this.hrResponse = this.uniform(0.5, 1.5);
        this.sbpOffset = this.uniform(-10, 10) + (patient.age >= 65 ? 15 : 0);
      }
      if (patient.betaBlocker) this.hrResponse *= 0.25;
      const hb0 = String(patient.sex).toLowerCase() === "female" ? 13.0 : 14.5;
      this.redCells = this.volume * hb0 * 3 / 100;
      this.transfused = 0;
      this.current = null;
      this.updateVitals();
      this.baselineMap = this.current.map;
      if (patient.initialBloodLoss_mL > 0) {
        const lost = Math.min(patient.initialBloodLoss_mL, this.volume * 0.5);
        this.redCells -= lost * this.redCells / this.volume;
        this.volume -= lost;
        this.updateVitals();
      }
      return true;
    }

    apneaDesaturation() {
      if (this.apneaStart < 0 || this.time < this.apneaStart) return 0;
      const endDrop = 10 * (this.apneaEnd - this.apneaStart) / this.apneaT90;
      if (this.time <= this.apneaEnd) return 10 * (this.time - this.apneaStart) / this.apneaT90;
      return Math.max(0, endDrop * (1 - (this.time - this.apneaEnd) / 30));
    }

    /** Schwere 0..1 (Spannungspneu, SHT) bzw. Blutverlust einer Verletzung — für dynamische Befunde. */
    injuryLevel(injuryId) {
      let level = 0;
      for (const t of Object.values(this.tension)) if (t.inj.injuryId === injuryId) level = Math.max(level, t.level);
      for (const b of Object.values(this.brain)) if (b.inj.injuryId === injuryId) level = Math.max(level, b.level);
      for (const b of Object.values(this.bleeds)) if (b.inj.injuryId === injuryId && spaceOf(b.inj.compartment) === "Pericardium") level = Math.max(level, this.tamponadeLevel());
      return level;
    }
    pericardialVolume() {
      if (this.periOpen) return 0;
      let v = 0;
      for (const b of Object.values(this.bleeds)) if (spaceOf(b.inj.compartment) === "Pericardium") v += b.lost;
      return Math.max(0, v - this.periRemoved);
    }
    tamponadeLevel() { return Math.min(1, pericardialPressure(this.pericardialVolume()) / C.PeriArrest); }
    injuryBloodLoss(injuryId) {
      let lost = 0;
      for (const b of Object.values(this.bleeds)) if (b.inj.injuryId === injuryId) lost += b.lost;
      return lost;
    }

    applyInjury(inj) {
      if (inj.effect === "Hemorrhage") this.bleeds[inj.compartment] = { inj, multiplier: 1, lost: 0, clotTimer: 0, clotted: false };
      else if (inj.effect === "TensionPneumothorax") this.tension[inj.compartment] = { inj, level: 0, rateFactor: 1, drained: false };
      else if (inj.effect === "TraumaticBrainInjury") this.brain[inj.compartment] = { inj, level: Math.max(0, Math.min(1, inj.initialLevel || 0)), stopped: false };
    }

    applyIntervention(iv) {
      switch (iv.type) {
        case "Positioning": {
          const pos = Positions[iv.target || ""];
          if (pos) { this.position = pos; this.positionId = iv.target; this.updateVitals(); }
          break;
        }
        case "HemorrhageControl": {
          for (const t of String(iv.target || "").split(",")) { const b = this.bleeds[t.trim()]; if (b) b.multiplier = Math.min(b.multiplier, iv.rateMultiplier); }
          break;
        }
        case "FluidInfusion": this.infusions.push({ compound: iv.compound, remaining: iv.volume_mL, rate: iv.rate_mL_min, warmed: this.fluidWarmer }); break;
        case "Medication": {
          const f = dose(iv);
          if (iv.compound === "TXA") { if (f >= 0.5) this.txa = true; }
          else if (iv.compound === "Fibrinogen") this.fib += C.FibConcentrate_g * f / (Math.max(500, this.volume - this.redCells) / 1000 * C.FibNormal);
          else if (iv.compound === "Calcium") this.calciumGiven += f;
          else if (C.Drugs[iv.compound] && f > 0) this.drugs.push([iv.compound, this.time, f * (LeanDosedDrugs.has(iv.compound) ? Body.leanDoseFactor(this.bmi, this.male) : 1)]);
          this.updateVitals();
          break;
        }
        case "Supportive":
          if (iv.compound === "Warming") this.warming = true;
          if (iv.compound === "FluidWarmer") this.fluidWarmer = true;
          break;
        case "Oxygen": this.oxygen = true; break;
        case "NeedleDecompression": {
          const t = this.tension[iv.target];
          const reach = Body.needleReach(this.bmi, iv.site === "aal", iv.doseValue > 0 ? iv.doseValue : NeedleDefaultLength);
          if (t && !t.drained && this.random() < iv.successProbability * reach) {
            t.level = Math.min(t.level, C.TpLevelAfterNeedle);
            t.rateFactor = Math.min(t.rateFactor, C.TpRateAfterNeedle);
          }
          break;
        }
        case "Intubation": {
          if (this.intubated) break;
          let attempts = 1;
          const pFirst = Body.intubationFirstPass(this.bmi);
          while (attempts < IntubationMaxAttempts && this.random() >= pFirst) attempts++;
          this.lastIntubationAttempts = attempts;
          this.apneaStart = this.time; this.apneaEnd = this.time + attempts * IntubationAttempt;
          this.apneaT90 = Body.apneaTimeTo90(this.bmi) * (this.oxygen ? 1 : NoPreoxygenationFactor);
          this.intubated = true;
          this.updateVitals();
          break;
        }
        case "Vasopressor": this.pressor = Math.max(0, dose(iv)); break;
        case "Osmotherapy": for (const b of Object.values(this.brain)) b.level = Math.max(0, b.level - C.TbiOsmotherapyReduction); break;
        case "NeurosurgicalDecompression": for (const b of Object.values(this.brain)) { b.level = Math.min(b.level, C.TbiLevelAfterSurgery); b.stopped = true; } break;
        case "ChestDrain": { const t = this.tension[iv.target]; if (t) { t.level = 0; t.drained = true; } break; }
        case "Pericardiocentesis":
          if (!this.periOpen && this.random() < iv.successProbability) { this.periRemoved += C.PericardiocentesisShare * this.pericardialVolume(); this.updateVitals(); }
          break;
        case "Thoracotomy":
          if (this.arrest) {
            if (!this.arrestTamponade || this.random() >= C.ThoracotomyRoscProbability) break;
            this.arrest = false; this.arrestTamponade = false;
          }
          this.periOpen = true;
          for (const t of String(iv.target || "Pericardium").split(",")) { const b = this.bleeds[t.trim()]; if (b) b.multiplier = Math.min(b.multiplier, iv.rateMultiplier); }
          this.updateVitals();
          break;
      }
    }

    advance(dt) {
      if (dt <= 0) return;
      this.time += dt;
      const minutes = dt / 60;
      const cur = this.current;
      if (!this.arrest) {
        const map = cur.map, spaceVol = {};
        for (const b of Object.values(this.bleeds)) { const sp = spaceOf(b.inj.compartment); spaceVol[sp] = (spaceVol[sp] || 0) + b.lost; }
        const back = (b, v) => {
          const sp = spaceOf(b.inj.compartment);
          if (sp === "") return 0;
          if (sp === "Peritoneum") return C.IapBaseline * Math.exp(v / (C.IapBaseline * C.AbdominalCompliance));
          if (sp === "Pericardium") return v <= 0 ? 0 : pericardialPressure(this.pericardialVolume());
          if (!(b.inj.maxTotalLoss_mL > 0)) return 0;
          let x = v / b.inj.maxTotalLoss_mL;
          if (sp === "LeftChest" || sp === "RightChest") x = x * x * x;   // wie Mock: Pleura kubisch
          return x * pref(b);
        };
        const pref = (b) => b.inj.lesion === "venous" ? C.VenousPressure : this.baselineMap;
        const sh = (c) => { const st = Sites[c]; return st ? siteHeight(st[0], st[1], this.position, this.height) : 0; };
        for (const b of Object.values(this.bleeds)) {
          const coag = cur.coag;
          if (canClot(b.inj.lesion)) {
            if (map < C.RebleedMap && coag >= C.CoagClotMin) { b.clotTimer += dt; if (b.clotTimer >= C.ClotFormation_s) b.clotted = true; }
            else if (map >= C.RebleedMap || coag < C.CoagClotLost) { b.clotTimer = 0; b.clotted = false; }
          }
          const arterial = b.inj.lesion === "partial" || b.inj.lesion === "transection";
          const coagGain = 1 + (arterial ? C.CoagArterialGain : C.CoagDiffuseGain) * (1 - coag);
          const p = (b.inj.lesion === "venous" ? C.VenousPressure * map / this.baselineMap : map) - C.HydroPerM * sh(b.inj.compartment);
          const drive = Math.max(0, p - back(b, spaceVol[spaceOf(b.inj.compartment)])) / Math.max(0.5, pref(b) - back(b, 0));
          const rate = b.inj.baseRate_mL_min * this.bleedScale * b.inj.severity * b.multiplier * Math.sqrt(drive) * (b.clotted ? C.ClotFlowFactor : 1) * coagGain;
          const l = rate * minutes; b.lost += l;
          if (this.volume > 0) this.redCells -= l * this.redCells / this.volume;
          this.volume -= l;
        }
        for (const t of Object.values(this.tension)) {
          if (t.drained) continue;
          const rate = t.inj.progressionRate_per_min * t.inj.severity * t.rateFactor * (this.intubated ? C.TpFactorWhenVentilated : 1);
          t.level = Math.min(1, t.level + rate * minutes);
        }
        const insult = cur.sbp < 90 || cur.spo2 < 90;
        for (const b of Object.values(this.brain)) {
          if (b.stopped) continue;
          const rate = b.inj.progressionRate_per_min * b.inj.severity * (insult ? C.TbiSecondaryInsultFactor : 1);
          b.level = Math.min(1, b.level + rate * minutes);
        }
      }
      for (const inf of this.infusions) {
        const given = Math.min(inf.rate * minutes, inf.remaining);
        inf.remaining -= given;
        if (given <= 0) continue;
        const ret = C.Retention[inf.compound] != null ? C.Retention[inf.compound] : 0.3;
        const plasma = Math.max(500, this.volume - this.redCells);
        const plasmaIn = inf.compound === "Blood" ? given * (1 - 0.6) : given * ret;
        const conc = inf.compound === "Plasma" ? 1 : 0;
        this.factors = (this.factors * plasma + conc * plasmaIn) / (plasma + plasmaIn);
        this.fib = (this.fib * plasma + conc * plasmaIn) / (plasma + plasmaIn);
        const th = C.FluidThermal[inf.compound];
        if (th) {
          const tIn = inf.warmed ? C.FluidWarmerTemp : th[0];
          this.temp += given / 1000 * th[2] * th[1] * (tIn - this.temp) / (this.weight * C.BodyHeatCapacity);
        }
        this.volume += given * ret;
        if (inf.compound === "Blood") { this.redCells += given * 0.6; this.transfused += given; }
        if (inf.compound === "Plasma") this.transfused += given;
      }
      const lossNow = Math.max(0, 1 - this.volume / this.baselineVolume);
      if (!this.txa && !this.arrest && lossNow > 0.15) this.fib = Math.max(0, this.fib - C.LysisPerMinAt40 * (lossNow / 0.4) * minutes);
      if (this.warming) this.temp = Math.min(37, this.temp + C.ActiveWarming * dt / 3600);
      else this.temp -= C.ExposureCooling * (this.intubated ? C.AnesthesiaCoolingFactor : 1) * this.coolingFactor * dt / 3600;
      this.infusions = this.infusions.filter((i) => i.remaining > 0);
      this.redCells = Math.max(0, Math.min(this.redCells, this.volume));
      this.volume = Math.max(0, Math.min(this.volume, this.baselineVolume * 1.1));
      this.updateVitals();
    }

    ica() { return Math.min(1.3, BloodGas.calcium(this.transfused) + C.CalciumPerGram * this.calciumGiven); }
    drugEffects(f) {
      const r = { sbp: 1, hr: 0, resp: 0 };
      for (const [k, t0, df] of this.drugs) {
        const d = C.Drugs[k], w = drugLevel(d, (this.time - t0) / 60, df);
        if (w <= 0) continue;
        let pct = (d[0] + d[1] * f) * df;
        if (k === "Ketamin") pct = Math.max(0, pct);
        r.sbp *= Math.max(0.3, 1 + pct * w); r.hr += d[2] * df * w; r.resp = Math.max(r.resp, Math.min(1, d[3] * df * w));
      }
      return r;
    }

    updateVitals() {
      const f = Math.max(0, 1 - this.volume / this.baselineVolume);
      let tp = 0; for (const t of Object.values(this.tension)) tp = Math.max(tp, t.level);
      let tbi = 0; for (const b of Object.values(this.brain)) tbi = Math.max(tbi, b.level);
      const tam = this.tamponadeLevel();
      if (!this.arrest && (f >= C.ArrestThreshold || tp >= 1 || tbi >= 1 || tam >= 1)) {
        this.arrest = true;
        this.arrestTamponade = tam >= 1 && f < C.ArrestThreshold && tp < 1 && tbi < 1;
        this.arrestPea = tam >= 1 || tp >= 1;
      }
      const hb = this.volume > 0 ? this.redCells / this.volume * 100 / 3 : 0;
      if (this.arrest) {
        this.current = { hb, ph: 6.90, paco2: 70, pao2: 30, hco3: 4, potassium: 6.5, calcium: this.ica(), glucose: BloodGas.glucose(f),
          temp: this.temp, factors: this.factors, fib: this.fib * C.FibNormal, coag: 0,
          time: this.time, hr: 0, sbp: 0, dbp: 0, map: 0, rr: 0, spo2: 0, etco2: 5, bv: this.volume, loss: f,
          arrest: true, pea: !!this.arrestPea, gcs: 3, be: -20, lactate: 12, anisocoria: tbi >= C.TbiAnisocoriaLevel, intubated: this.intubated };
        return;
      }
      const m = this.mode;
      const fh = Math.max(0, 1 - (this.volume + this.position[5]) / this.baselineVolume);
      const gcs = Math.min(interp(tbi, C.TbiPoints, C.TbiGcs), loss(f, C.ShockGcs));
      let airway = !this.intubated && gcs <= 8 ? Math.min(1, (8 - gcs) / 5 + 0.2) : 0;
      const cushing = tbi > C.TbiCushingLevel ? (tbi - C.TbiCushingLevel) / (1 - C.TbiCushingLevel) : 0;
      const sbpDrop = tp > C.TpHypotensionOnset ? (tp - C.TpHypotensionOnset) / (1 - C.TpHypotensionOnset) * C.TpMaxSbpDrop : 0;
      const tamDrop = tam > C.TamOnset ? (tam - C.TamOnset) / (1 - C.TamOnset) * C.TamMaxSbpDrop : 0;
      const hr0 = Shock.hr(m, 0);
      const hr = (hr0 + this.hrBaseOffset + (Shock.hr(m, fh) - hr0) * this.hrResponse * this.hrAgeResponse) * this.hrScale;
      const fp = this.pedComp ? pediatricPressureLoss(fh) : fh;   // Kinder: Blutdruck fällt später
      const dr = this.drugEffects(f), ica = this.ica();
      const hypoCa = Math.max(0, Math.min(1, (1.0 - ica) / 0.4));
      const sbp = (Shock.sbp(m, fp) * this.sbpScale + this.sbpOffset - sbpDrop - tamDrop + 50 * cushing + C.VasopressorSbpRise * pressorEffect(this.pressor)) * dr.sbp - 15 * hypoCa;
      let dbp = (Shock.dbp(m, fp) * this.sbpScale + this.sbpOffset * 0.5 - sbpDrop * 0.6 - tamDrop * C.TamDbpShare + 25 * cushing + C.VasopressorDbpRise * pressorEffect(this.pressor)) * dr.sbp - 8 * hypoCa;
      if (tam > 0) dbp = Math.min(dbp, sbp - 10);
      const respDep = this.intubated ? 0 : dr.resp, rrFactor = 1 - 0.5 * respDep;
      airway = Math.max(airway, respDep);
      let spo2 = loss(f, SpO2Air) - C.TpMaxSpO2Drop * tp - C.AirwayMaxSpO2Drop * airway - C.TamMaxSpO2Drop * tam + (this.oxygen ? 3 : 0) + (this.intubated ? 3 : 0) - this.apneaDesaturation();
      spo2 = Math.max(50, Math.min(100, spo2));
      const be = Shock.be(f), hco3 = BloodGas.hco3(be), paco2 = BloodGas.paco2(hco3, this.intubated, airway, tp), ph = BloodGas.ph(hco3, paco2);
      this.current = {
        time: this.time,
        hr: hr + dr.hr + C.TpMaxHrAdd * tp + C.TamMaxHrAdd * tam - 35 * cushing,
        sbp, dbp, map: dbp + (sbp - dbp) / 3,
        rr: this.intubated ? 14 * this.rrScale : (Shock.rr(m, f) * this.rrScale + C.TpMaxRrAdd * tp + C.TamMaxRrAdd * tam - 6 * airway - 6 * cushing) * rrFactor,
        spo2,
        etco2: loss(f, EtCo2) - C.TpMaxEtCo2Drop * tp - C.TamMaxEtCo2Drop * tam + C.AirwayMaxEtCo2Rise * airway,
        be, lactate: Shock.lactate(f), hb, hco3, paco2, ph,
        pao2: BloodGas.pao2(spo2, this.oxygen, this.intubated), potassium: BloodGas.potassium(ph),
        calcium: ica, glucose: BloodGas.glucose(f),
        temp: this.temp, factors: this.factors, fib: this.fib * C.FibNormal, coag: coagulation(this.factors, this.fib, this.temp, ph, ica),
        gcs: roundHalfEven(gcs), anisocoria: tbi >= C.TbiAnisocoriaLevel, intubated: this.intubated,
        bv: this.volume, loss: f, arrest: false,
      };
    }
  }

  // ---------------------------------------------------------------- StateWatcher (Core/StateWatcher.cs)
  const StateTags = { Hypotension: "state:hypotension", Hypoxia: "state:hypoxia", GcsDrop: "state:gcs13", Gcs8: "state:gcs8", Anisocoria: "state:anisocoria", MapLowTbi: "state:map-low-tbi" };
  class StateWatcher {
    constructor() { this.hypo = this.hypox = this.g13 = this.g8 = this.aniso = this.mapLow = false; }
    check(v) {
      const out = [];
      if (v.arrest) return out;
      if (!this.hypo && v.sbp < 90) { this.hypo = true; out.push(["Hypotonie (RRsys < 90 mmHg)", StateTags.Hypotension]); }
      else if (this.hypo && v.sbp >= 95) this.hypo = false;
      if (!this.hypox && v.spo2 < 90) { this.hypox = true; out.push(["Hypoxie (SpO2 < 90 %)", StateTags.Hypoxia]); }
      else if (this.hypox && v.spo2 >= 92) this.hypox = false;
      if (!this.g13 && v.gcs > 0 && v.gcs <= 13) { this.g13 = true; out.push([`Bewusstseinsminderung (GCS ${v.gcs})`, StateTags.GcsDrop]); }
      if (!this.g8 && v.gcs > 0 && v.gcs <= 8) { this.g8 = true; out.push([`Bewusstlos (GCS ${v.gcs})`, StateTags.Gcs8]); }
      if (!this.aniso && v.anisocoria) { this.aniso = true; out.push(["Anisokorie", StateTags.Anisocoria]); }
      const severeTbi = v.gcs > 0 && v.gcs <= 8;
      if (!this.mapLow && severeTbi && v.map < 80) { this.mapLow = true; out.push(["MAD unter 80 mmHg bei schwerem SHT", StateTags.MapLowTbi]); }
      else if (this.mapLow && v.map >= 85) this.mapLow = false;
      return out;
    }
  }

  // ---------------------------------------------------------------- Assessment (Core/Assessment.cs)
  function evaluate(criteria, events) {
    const matches = (tag, prefixes) => tag != null && prefixes.some((p) => tag.startsWith(p));
    return (criteria || []).map((c) => {
      const matching = events.filter((e) => matches(e.tag, c.tags));
      const r = { criterion: c, count: matching.length, time: null, deadline: 0, outcome: "" };
      if (c.type === "maxCount") { r.outcome = matching.length <= c.limit ? "Met" : "Exceeded"; return r; }
      let start = 0;
      if (c.relativeTo) {
        const refs = events.filter((e) => matches(e.tag, [c.relativeTo]));
        if (!refs.length) { r.outcome = "NotApplicable"; return r; }
        start = Math.min(...refs.map((e) => e.time));
      }
      r.deadline = start + c.limit;
      const rel = c.onlyAfterReference ? matching.filter((e) => e.time >= start) : matching;
      r.time = rel.length ? Math.min(...rel.map((e) => e.time)) : null;
      r.outcome = r.time == null ? "Missed" : r.time <= r.deadline ? "Met" : "Late";
      return r;
    });
  }

  // ---------------------------------------------------------------- Coach (Data/Coach.cs): Tipp und Strategie nach xABCDE
  const COACH_PHASES = ["x", "A", "B", "C", "D", "E", "Bildgebung", "Verlauf"];
  const COACH_PHASE_NAMES = { x: "x – kritische Blutung", A: "A – Atemweg", B: "B – Atmung", C: "C – Kreislauf", D: "D – Neurologie",
    E: "E – Entkleiden, Wärme", Bildgebung: "Bildgebung und Versorgung", Verlauf: "Re-Evaluation", Vermeiden: "Vermeiden" };
  const SURVEY_REGIONS = ["Thorax", "Abdomen", "Becken", "Oberschenkel rechts", "Oberschenkel links", "Kopf"];
  const BODY_CHECK = ["Unterschenkel rechts", "Unterschenkel links", "Arm rechts", "Arm links"];
  const coachSpecific = (tag) => ["intervention:HemorrhageControl", "intervention:NeedleDecompression", "intervention:ChestDrain",
    "intervention:NeurosurgicalDecompression", "intervention:Osmotherapy", "intervention:Medication:Antibiotic", "imaging:cct"].some((p) => tag.startsWith(p));
  function coachKnown(c, si, d) {
    if ((d.effects || []).some((e) => e.effectType === "Hemorrhage" && (e.lesion === "partial" || e.lesion === "transection")
      && ["Extremity", "LeftArm", "RightArm", "RightUpperArmArtery", "LeftUpperArmArtery", "RightPoplitealArtery", "LeftPoplitealArtery"].includes(e.compartment))) return true;
    for (const e of c.events) {
      if (e.tag == null || e.time < si.onsetTime_s) continue;
      if (e.tag === "exam:" + d.region || e.tag === "diagnosis:" + d.id) return true;
      if (e.tag.startsWith("result:Imaging:")) {
        const m = c.imaging.find((x) => x.id === e.tag.substring(15));
        if (m && (d.imaging || []).some((f) => m.covers.includes(f.modality))) return true;
      }
    }
    return false;
  }
  function* coachLinked(c, tag) {
    for (const si of c.scenario.injuries || []) {
      const d = c.injury(si.injuryId);
      if (!d) continue;
      const same = (d.criteria || []).some((x) => (x.tags || []).includes(tag));
      const parts = tag.split(":"), target = parts.length > 2 ? parts[2] : "";
      const place = (d.effects || []).some((e) => target.split(",").includes(e.compartment));
      const brain = ["intervention:NeurosurgicalDecompression", "intervention:Osmotherapy", "imaging:cct"].some((p) => tag.startsWith(p))
        && (d.effects || []).some((e) => e.effectType === "TraumaticBrainInjury");
      if (same || place || brain) yield d.id;
    }
  }
  function coachPhase(tag) {
    if (tag.startsWith("exam:")) {
      const r = tag.substring(5);
      return r === "Thorax" ? "B" : r === "Kopf" ? "D" : r === "Abdomen" || r === "Becken" || r.startsWith("Oberschenkel") ? "C" : "E";
    }
    if (tag.startsWith("imaging:")) return tag === "imaging:efast" ? "C" : tag === "imaging:cct" ? "D" : "Bildgebung";
    if (tag.startsWith("intervention:HemorrhageControl:Extremity") || tag.startsWith("intervention:HemorrhageControl:LeftArm")) return "x";
    if (tag.startsWith("intervention:Intubation")) return "A";
    if (["intervention:Oxygen", "intervention:NeedleDecompression", "intervention:ChestDrain"].some((p) => tag.startsWith(p))) return "B";
    if (tag.startsWith("intervention:NeurosurgicalDecompression") || tag.startsWith("intervention:Osmotherapy")) return "D";
    if (tag.startsWith("intervention:HemorrhageControl")) return tag.includes("laparotomie") || tag.includes("angio_op") ? "Bildgebung" : "C";
    if (tag.startsWith("intervention:Medication:Antibiotic") || tag.startsWith("intervention:Supportive")) return "E";
    return "C";
  }
  const coachDef = (c, tag) => c.interventions.find((d) => `intervention:${d.type}:${d.target ? d.target : d.compound}:${d.id}`.startsWith(tag));
  const coachKey = (c, tag) => tag.startsWith("exam:") ? tag : tag.startsWith("imaging:") ? tag.substring(8) : (coachDef(c, tag) || {}).id || tag;
  function coachAction(c, tag, description) {
    if (tag.startsWith("exam:")) return `${tag.substring(5)} untersuchen`;
    if (tag.startsWith("imaging:")) { const m = c.imaging.find((x) => x.id === tag.substring(8)); return m ? m.label : description; }
    const d = coachDef(c, tag); return d ? d.label : description;
  }
  function coachCandidates(c, onlyKnown) {
    const v = c.vitals, now = v.time, ev = c.events, items = [];
    const active = (c.scenario.injuries || []).filter((si) => (onlyKnown ? si.onsetTime_s <= now : true))
      .map((si) => ({ si, def: c.injury(si.injuryId) })).filter((x) => x.def);
    const known = new Set(active.filter((x) => !onlyKnown || coachKnown(c, x.si, x.def)).map((x) => x.def.id));
    for (const r of evaluate(c.scenario.assessment || [], ev)) {
      const cr = r.criterion;
      if (r.outcome === "NotApplicable" && onlyKnown) continue;
      const tag = cr.tags[0];
      if (cr.type === "maxCount") { items.push({ phase: "Vermeiden", key: tag, action: cr.description, why: cr.rationale, deadline: null, done: null, missed: r.outcome === "Exceeded", treats: false }); continue; }
      if (onlyKnown && coachSpecific(tag) && ![...coachLinked(c, tag)].some((id) => known.has(id))) continue;
      items.push({ phase: coachPhase(tag), key: coachKey(c, tag), action: coachAction(c, tag, cr.description), why: cr.rationale, treats: coachSpecific(tag),
        deadline: r.outcome === "NotApplicable" ? null : r.deadline, done: r.time,
        missed: (r.outcome === "Missed" && now > r.deadline) || r.outcome === "Late" });
    }
    const first = (prefix) => { const e = ev.find((x) => x.tag != null && x.tag.startsWith(prefix)); return e ? e.time : null; };
    const add = (phase, key, action, why, tagPrefix) => {
      if (items.some((i) => i.key === key)) return;
      items.push({ phase, key, action, why, deadline: null, done: first(tagPrefix), missed: false, treats: false });
    };
    const shock = !v.arrest && (v.sbp < 90 || v.hr > 110 || v.be < -6);
    const bleeding = active.some((x) => (x.def.effects || []).some((e) => e.effectType === "Hemorrhage"));
    const vit = `HF ${Math.round(v.hr)}, RR ${Math.round(v.sbp)}/${Math.round(v.dbp)}`;
    if (onlyKnown && v.gcs <= 8 && !v.intubated)
      add("A", "intubation", "Atemweg sichern: Narkose und Intubation", `GCS ${v.gcs} – Schutzreflexe unsicher (GCS ≤ 8: Intubation, S3 GoR A). Im Schock Einleitung vorsichtig dosieren (Ketamin oder reduziertes Propofol).`, "intervention:Intubation");
    add("B", "o2", "Sauerstoff geben", "Jeder Schwerverletzte bekommt O2, bis die Oxygenierung gesichert ist.", "intervention:Oxygen");
    add("B", "exam:Thorax", "Thorax untersuchen", "Atemgeräusch, Thoraxbewegung, Trachea, Halsvenen: Spannungspneu und Hämatothorax ausschließen.", "exam:Thorax");
    if (c.noAccess)
      add("C", "zugang_iv", "Gefäßzugang legen (i.v., nach 2 Fehlversuchen i.o.)",
        "Ohne Zugang keine Blutprodukte und Medikamente. Großlumig peripher; scheitert es (Adipositas, Schock), intraossär.", "access:");
    add("C", "bga", "BGA abnehmen", "Base Excess und Laktat zeigen den Schock früher als Puls und Blutdruck; Hb, Calcium, Kalium.", "intervention:BloodGas::");
    for (const region of ["Abdomen", "Becken", "Oberschenkel rechts", "Oberschenkel links"])
      add("C", "exam:" + region, `${region} untersuchen`, "Blutungsquellen suchen: Thorax, Abdomen, Becken, lange Röhrenknochen (und nach außen).", "exam:" + region);
    if (onlyKnown ? shock : bleeding) {
      add("C", "efast", "eFAST", "Freie Flüssigkeit im Bauch, Perikard, Pneumothorax – am Bett in 1 min.", "imaging:efast");
      add("C", "ek", "Blutprodukte: EK, dazu FFP etwa 1:1", onlyKnown ? `Schockzeichen (${vit}). Früh Blut statt viel Kristalloid; permissive Hypotonie RRsys 80–90 ohne SHT.` : "Bei Schockzeichen früh Blutprodukte, Kristalloide restriktiv.", "intervention:FluidInfusion:Blood");
      add("C", "txa", "Tranexamsäure 1 g", "Bei relevanter Blutung so früh wie möglich, spätestens 3 h nach Trauma (CRASH-2).", "intervention:Medication:TXA");
    }
    const units = ev.filter((e) => e.tag != null && e.tag.startsWith("intervention:FluidInfusion:Blood")).length;
    if (onlyKnown ? units >= 2 : bleeding) {
      add("C", "ffp", "Plasma (FFP) zu den EK", "Nur EK verdünnt die Gerinnungsfaktoren; Massivtransfusion EK:FFP 1:1 bis 2:1.", "intervention:FluidInfusion:Plasma");
      if (!onlyKnown || v.calcium < 1.1)
        add("C", "calcium", "Calcium substituieren", `Citrat aus Blutprodukten senkt das ionisierte Calcium${onlyKnown ? ` (aktuell ${v.calcium.toFixed(2).replace(".", ",")} mmol/L)` : ""}; < 1,0 mmol/L schwächt Herz und Gerinnung.`, "intervention:Medication:Calcium");
    }
    add("D", "exam:Kopf", "Kopf untersuchen: GCS, Pupillen", "Bewusstsein, Pupillen, Lateralisation – SHT früh erkennen.", "exam:Kopf");
    add("E", "waerme", "Wärmeerhalt und Infusionswärmer", `Hypothermie verschlechtert die Gerinnung (letale Trias)${onlyKnown && v.temp > 0 ? `; aktuell ${de1(v.temp)} °C` : ""}.`, "intervention:Supportive:Warming");
    for (const region of BODY_CHECK)
      add("E", "exam:" + region, `${region} untersuchen (Bodycheck)`, "Komplett entkleiden und alles ansehen: offene Frakturen, Wunden, Durchblutung.", "exam:" + region);
    const primaryDone = SURVEY_REGIONS.every((r) => first("exam:" + r) != null);
    if (!onlyKnown || primaryDone) {
      if (onlyKnown && shock) add("Bildgebung", "instabil", "Instabil: nicht ins CT – Blutungsquelle stoppen", `${vit}. Erst Blutung kontrollieren (Beckengurt, Not-OP/Angiographie, Laparotomie), dann CT.`, "\u0000");
      else add("Bildgebung", "ct_ganzkoerper", "Ganzkörper-CT", "Nach dem Primary Survey beim stabilen Patienten (S3: Polytrauma-Spirale).", "imaging:ct_ganzkoerper");
    }
    return items;
  }
  const coachOrder = (p) => COACH_PHASES.indexOf(p);
  function coachTip(c) {
    if (c.vitals.arrest) return { phase: "C", key: "arrest", action: "Kreislaufstillstand: Reanimation", why: "Traumatischer Stillstand: Ursachen behandeln (Hypovolämie, Spannungspneu, Hypoxie, Tamponade). Der Fall endet hier – im Debriefing nachsehen, was gefehlt hat.", deadline: null, done: null };
    const open = coachCandidates(c, true).filter((i) => i.done == null && i.phase !== "Vermeiden");
    open.sort((a, b) => coachOrder(a.phase) - coachOrder(b.phase) || (a.treats ? 0 : 1) - (b.treats ? 0 : 1) || (a.deadline ?? Infinity) - (b.deadline ?? Infinity));
    return open[0] || { phase: "Verlauf", key: "nibp", action: "Re-Evaluation nach xABCDE", deadline: null, done: null,
      why: "Primary Survey abgeschlossen. Vitalwerte im Blick behalten (NIBP messen), BGA in 10–15 min kontrollieren, nach jeder Maßnahme und jeder Verschlechterung wieder bei x/A beginnen." };
  }
  function coachStrategy(c) {
    const ord = (i) => (i.phase === "Vermeiden" ? 99 : coachOrder(i.phase));
    return coachCandidates(c, false).sort((a, b) => ord(a) - ord(b) || (a.deadline ?? Infinity) - (b.deadline ?? Infinity));
  }
  function coachCautions(c) {
    return evaluate(c.scenario.assessment || [], c.events)
      .filter((r) => r.criterion.type === "maxCount" && r.criterion.tags.every((t) => !t.startsWith("state:") && !t.startsWith("warning:")) && r.count >= r.criterion.limit)
      .map((r) => `Grenze erreicht: ${r.criterion.description}`);
  }
  function coachStatus(i, now) {
    if (i.phase === "Vermeiden") return i.missed ? "überschritten" : "eingehalten";
    if (i.done != null) return `erledigt ${clock(i.done)}` + (i.missed ? " (zu spät)" : "");
    if (i.deadline != null) return now > i.deadline ? `überfällig (Ziel ${clock(i.deadline)})` : `offen, Ziel bis ${clock(i.deadline)}`;
    return "offen";
  }

  function shockClass(f) { return f < 0.15 ? "I" : f < 0.30 ? "II" : f < 0.40 ? "III" : "IV"; }

  // ---------------------------------------------------------------- Simulation (Simulation/SimulationManager.cs)
  const clock = (s) => { const t = Math.floor(s); return `${String(Math.floor(t / 60)).padStart(2, "0")}:${String(t % 60).padStart(2, "0")}`; };
  const de1 = (x) => x.toFixed(1).replace(".", ",");

  class Simulation {
    constructor(data, scenarioId, mode, seed, ctInTraumaRoom) {
      this.data = data;
      this.ctInTraumaRoom = !!ctInTraumaRoom;
      this.imaging = Object.fromEntries(data.imaging.modalities.map((m) => [m.id, m]));
      this.awayUntil = -1;
      this.accessDue = -1;
      this.scenario = typeof scenarioId === "object" ? scenarioId : data.scenarios.find((s) => s.id === scenarioId);
      this.injuries = Object.fromEntries(data.injuries.injuries.map((i) => [i.id, i]));
      this.interventions = Object.fromEntries(data.interventions.interventions.map((i) => [i.id, i]));
      this.engine = new MockEngine(seed, mode);
      this.engine.initialize(this.scenario.patient);
      this.pending = this.scenario.injuries.slice();
      this.delayed = [];
      this.watcher = new StateWatcher();
      this.events = [];
      this.samples = [this.engine.current];
      this.nextSample = 5;
      this.used = new Set();
      this.suspected = new Set();
      this.imagingResults = [];
      this.labResults = [];
      this.ended = false;
      this.step = 0.1;
      this.log(`Szenario „${this.scenario.title}“ gestartet (${this.engine.name})`, null);
      this.hasAccess = !this.scenario.patient.noPrehospitalAccess;
      if (!this.hasAccess) this.log("Kein Gefäßzugang (präklinisch nicht gelegt)", "info:no-access");
    }
    get vitals() { return this.engine.current; }
    get isAway() { return this.engine.current.time < this.awayUntil; }
    log(message, tag) { this.events.push({ time: this.engine.current.time, message, tag }); }

    /** Für Tipp und Strategie (Data/Coach.cs). */
    coachContext() {
      return { scenario: this.scenario, injury: (id) => this.injuries[id] || null, interventions: this.data.interventions.interventions,
        imaging: this.data.imaging.modalities, events: this.events, vitals: this.engine.current, noAccess: !this.hasAccess };
    }

    /** Rückt um dt Sekunden in Schritten von 0,1 s vor (wie SimulationManager.Update). */
    advance(dt) {
      let remaining = dt;
      while (remaining > 1e-9 && !this.ended && !this.engine.current.arrest) {
        const t = this.engine.current.time;
        for (let i = this.pending.length - 1; i >= 0; i--) {
          const si = this.pending[i];
          if (si.onsetTime_s > t) continue;
          const def = this.injuries[si.injuryId];
          for (const e of def.effects) this.engine.applyInjury({ injuryId: si.injuryId, effect: e.effectType, compartment: e.compartment, severity: si.severity,
            baseRate_mL_min: e.baseRate_mL_min, maxTotalLoss_mL: e.maxTotalLoss_mL, lesion: e.lesion || "", progressionRate_per_min: e.progressionRate_per_min, initialLevel: e.initialLevel || 0 });
          this.log(`Verletzung aktiv: ${def.name}`, "injury:" + si.injuryId);
          this.pending.splice(i, 1);
        }
        for (let i = this.delayed.length - 1; i >= 0; i--) {
          const d = this.delayed[i];
          if (d.due > t) continue;
          if (d.result) {
            const img = d.result.startsWith("Befund ");
            if (d.bga) this.labResults.push({ time: t, ...d.bga });
            this.log(d.result, img ? "result:Imaging:" + d.iv.id : "result:" + d.iv.type);
            if (img) { this.imagingResults.push({ time: t, id: d.iv.id, label: d.label, lines: d.lines, images: d.images });
              if (this.awayUntil > 0 && t >= this.awayUntil - 1e-6) { this.awayUntil = -1; this.log("Patient zurück im Schockraum", "transport:back"); } }
          }
          else { this.engine.applyIntervention(d.iv); this.log(`Wirksam: ${d.label}`, "effect:" + d.iv.type); this.logIntubationAttempts(d.iv); }
          this.delayed.splice(i, 1);
        }
        this.triggerAccess();
        this.engine.advance(this.step);
        for (const [msg, tag] of this.watcher.check(this.engine.current)) this.log(msg, tag);
        if (this.engine.current.time >= this.nextSample) { this.samples.push(this.engine.current); this.nextSample += 5; }
        remaining -= this.step;
      }
      if (this.engine.current.arrest && !this.arrestLogged) { this.arrestLogged = true; this.samples.push(this.engine.current); this.log("Kreislaufstillstand", "arrest"); }
    }

    /** Wie InterventionController.Apply: Definition aus interventions.json. Gibt false zurück, wenn nicht (mehr) möglich. */
    apply(id, doseValue) {
      const def = this.interventions[id];
      if (!def || this.ended || this.engine.current.arrest || this.isAway) return false;
      if (def.once && this.used.has(id)) return false;
      if (!this.hasAccess && NEEDS_ACCESS.has(def.type)) { this.log(`Nicht möglich: kein Gefäßzugang (${def.logLabel || def.label})`, "warning:no-access"); return false; }
      this.used.add(id);
      const dosed = def.dose && doseValue != null;
      const iv = { id: def.id, type: def.type, target: def.target || null, compound: def.compound || null, volume_mL: def.volume_mL,
        rate_mL_min: def.rate_mL_min, rateMultiplier: def.rateMultiplier, successProbability: def.successProbability,
        doseFactor: dosed && def.dose.reference > 0 ? doseValue / def.dose.reference : 1,
        doseValue: dosed ? doseValue : 0, site: def.site || null };
      const tag = `intervention:${iv.type}:${iv.target || iv.compound || ""}:${iv.id}`;
      if (iv.type === "VascularAccess") return this.startAccess(iv, def.logLabel || def.label, tag);
      const weight = this.scenario.patient.weight_kg;
      const label = (def.logLabel || def.label) + (dosed ? " " + formatDose(def.dose, doseValue, weight) : "");
      if (dosed && !doseUsual(def.dose, doseValue))
        this.pendingWarning = [`Warnung: Dosis ${formatDose(def.dose, doseValue, weight)} außerhalb des üblichen Bereichs ` +
          `(${formatDose(def.dose, def.dose.usualMin, 0)} bis ${formatDose(def.dose, def.dose.usualMax, 0)})`, "warning:dose:" + def.id];
      const v = this.engine.current;
      if (iv.type === "BloodGas") {
        const coag = iv.compound === "Coag";
        const result = coag ? `Gerinnung (abgenommen ${clock(v.time)}): ` + coagReport(v) : `BGA-Ergebnis (abgenommen ${clock(v.time)}): ` + bloodGasReport(v);
        this.delayed.push({ due: v.time + def.effectDelay_s, iv, label, result,
          bga: { sampled: v.time, values: coag ? coagValues(v) : bloodGasValues(v), title: coag ? "Gerinnung" : "BGA" } });
        this.log(`Maßnahme: ${label}`, tag);
        this.warnContraindicated(def);
        return true;
      }
      if (def.effectDelay_s > 0) {
        this.delayed.push({ due: v.time + def.effectDelay_s, iv, label, result: null });
        this.log(`Angeordnet: ${label} (wirksam in ca. ${Math.round(def.effectDelay_s / 60)} min)`, tag);
        this.warnContraindicated(def);
        return true;
      }
      this.engine.applyIntervention(iv);
      this.log(`Maßnahme: ${label}`, tag);
      this.logIntubationAttempts(iv);
      this.warnContraindicated(def);
      return true;
    }

    /** Wie SimulationManager.StartAccess: i.v. bis zu 2 Versuche (Misserfolg nach BMI), i.o. bis zu 2 Versuche (91 %). */
    startAccess(iv, label, tag) {
      if (this.hasAccess && iv.compound !== "io") { this.log(`${label}: Zugang liegt bereits`, tag); return true; }
      if (this.accessDue >= 0) { this.log("Zugang wird gerade gelegt", null); return false; }
      const io = iv.compound === "io", p = this.scenario.patient;
      const pOk = io ? IO_SUCCESS : 1 - Body.venousAccessFailure(p.weight_kg > 0 ? Body.bmi(p.weight_kg, p.height_cm) : 24);
      let attempts = 1, ok = Math.random() < pOk;
      if (!ok) { attempts = 2; ok = Math.random() < pOk; }
      this.accessDue = this.engine.current.time + attempts * ACCESS_ATTEMPT;
      this.access = { ok, kind: io ? "io" : "iv", attempts };
      this.log(`Maßnahme: ${label}`, tag);
      return true;
    }
    triggerAccess() {
      if (this.accessDue < 0 || this.engine.current.time < this.accessDue) return;
      const a = this.access, what = a.kind === "io" ? "Intraossärer Zugang (Tibia)" : "Periphervenöser Zugang";
      if (a.ok) { this.hasAccess = true; this.log(`${what} liegt` + (a.attempts > 1 ? ` (im ${a.attempts}. Versuch)` : ""), "access:" + a.kind); }
      else this.log(`${what} gescheitert (${a.attempts} Versuche)` + (a.kind === "iv" ? " – i.o.-Zugang erwägen" : ""), "access-failed:" + a.kind);
      this.accessDue = -1;
    }

    /** Wie SimulationManager.LogIntubationAttempts. */
    logIntubationAttempts(iv) {
      const n = this.engine.lastIntubationAttempts;
      if (iv.type !== "Intubation" || !(n > 1)) return;
      this.log(`Intubation erst im ${n}. Versuch (ca. ${n * IntubationAttempt} s Apnoe, Sättigung fällt)`, "event:intubation-attempts:" + n);
    }

    /** Wie InterventionController.WarnContraindicated: Warnung, wenn eine aktive Verletzung die Maßnahme verbietet. */
    warnContraindicated(def) {
      if (this.pendingWarning) { this.log(...this.pendingWarning); this.pendingWarning = null; }
      const t = this.engine.current.time;
      if ((def.contraindicatedBy || []).some((id) => this.scenario.injuries.some((si) => si.injuryId === id && si.onsetTime_s <= t)))
        this.log(`Warnung: ${def.label} kontraindiziert — ${def.contraindicationNote}`, "warning:contraindicated:" + def.id);
    }

    /** Wie SimulationManager.RequestImaging. Gibt false zurück, wenn nicht möglich. */
    requestImaging(id) {
      const m = this.imaging[id];
      if (!m || this.ended || this.engine.current.arrest || this.isAway) return false;
      const v = this.engine.current;
      const transport = m.transport_s > 0 && !(m.isCT && this.ctInTraumaRoom);
      const total = m.duration_s + (transport ? m.transport_s : 0);
      const tags = this.events.map((e) => e.tag).filter(Boolean);
      const lines = [], images = [];
      const p = this.scenario.patient, bmi = p && p.weight_kg > 0 ? Body.bmi(p.weight_kg, p.height_cm) : 0;
      const sono = m.covers.includes("eFAST"), miss = sono && bmi > 0 ? Body.efastMiss(bmi) : 0;
      for (const si of this.scenario.injuries) {
        if (si.onsetTime_s > v.time) continue;
        for (const f of this.injuries[si.injuryId].imaging || []) {
          if (!m.covers.includes(f.modality)) continue;
          if (f.modality === "eFAST" && miss > 0 && Math.random() < miss) continue;   // übersehen (Adipositas, Armstrong 2023)
          const resolved = f.resolvedByTag && tags.some((x) => x.startsWith(f.resolvedByTag));
          lines.push(resolved && f.resolvedFinding ? f.resolvedFinding : f.finding);
          if (f.image && !resolved) images.push({ src: f.image, credit: f.imageCredit });
        }
      }
      if (!lines.length) lines.push(m.normalFinding);
      if (sono && bmi >= 30) lines.push("Eingeschränkte Schallbedingungen (Adipositas), Beurteilbarkeit vermindert.");
      this.log(`Bildgebung: ${m.logLabel}` + (transport ? " (Transport in die Radiologie)" : m.isCT ? " (CT im Schockraum)" : ""), "imaging:" + m.id);
      if (transport) {
        this.awayUntil = v.time + total;
        if (v.sbp < 90) this.log("Warnung: hämodynamisch instabiler Patient verlässt den Schockraum", "warning:unstable-transport");
      }
      this.delayed.push({ due: v.time + total, iv: { type: "Supportive", id: m.id }, label: m.label, result: `Befund ${m.label}: ` + lines.join(" "), lines, images });
      return true;
    }

    /** Wie BodyRegion.Examine. */
    examine(region) {
      if (this.ended || this.isAway) return null;
      const t = this.engine.current.time;
      // Verletzungsbefunde (fest und dynamisch) oder Normalbefund (wie Data/Examination.cs)
      const v = this.engine.current;
      const findings = examFindings(region, this.scenario, (id) => this.injuries[id], this.data.findings, {
        time: t, bodyLoss: v.loss, level: (id) => this.engine.injuryLevel(id), lost: (id) => this.engine.injuryBloodLoss(id), events: this.events });
      const pathological = this.scenario.injuries.some((si) => si.onsetTime_s <= t && this.injuries[si.injuryId].region === region);
      if (region === "Kopf") {
        const v = this.engine.current;
        findings.push(`Aktuell GCS ${v.gcs}` + (v.intubated ? " (sediert/beatmet)" : ""));
        findings.push(v.anisocoria ? "Pupillen anisokor: eine Pupille weit und lichtstarr" : "Pupillen isokor, prompt lichtreagibel");
      }
      this.log(`Untersuchung: ${region}` + (pathological ? "" : " (unauffällig)"), "exam:" + region);
      return findings;
    }

    /** Verdachtsdiagnose setzen oder zurücknehmen (wie SimulationManager.ToggleSuspected). */
    toggleSuspected(injuryId) {
      if (this.ended) return;
      const diff = this.data.differentials && this.data.differentials.differentials.find((d) => d.id === injuryId);
      const name = diff ? diff.name : this.injuries[injuryId].name;
      if (this.suspected.has(injuryId)) { this.suspected.delete(injuryId); this.log(`Verdacht verworfen: ${name}`, "diagnosis-retracted:" + injuryId); }
      else { this.suspected.add(injuryId); this.log(`Verdachtsdiagnose: ${name}`, "diagnosis:" + injuryId); }
    }

    end() {
      if (this.ended) return;
      this.samples.push(this.engine.current);
      this.log("Szenario beendet", "end");
      this.ended = true;
    }

    /** Daten fürs Debriefing (SessionLog.BuildDebrief), strukturiert statt als Rich-Text. */
    debrief() {
      const s = this.samples, last = this.engine.current;
      const alive = s.filter((v) => !v.arrest);
      const maxLoss = Math.max(...s.map((v) => v.loss));
      const results = evaluate(this.scenario.assessment, this.events).filter((r) => r.outcome !== "NotApplicable");
      return {
        mode: this.engine.mode, duration: last.time, arrest: last.arrest, last,
        maxLoss, shockClass: shockClass(maxLoss),
        maxHr: alive.length ? Math.max(...alive.map((v) => v.hr)) : null,
        minSbp: alive.length ? Math.min(...alive.map((v) => v.sbp)) : null,
        minSpo2: alive.length ? Math.min(...alive.map((v) => v.spo2)) : null,
        comparison: maxLoss >= 0.15 ? {
          textbook: { hr: Shock.hr("Textbook", maxLoss), sbp: Shock.sbp("Textbook", maxLoss) },
          registry: { hr: Shock.hr("Registry", maxLoss), sbp: Shock.sbp("Registry", maxLoss) },
          be: Shock.be(maxLoss),
        } : null,
        results, events: this.events.slice(),
        diagnoses: evaluateDiagnoses(this.scenario.injuries, this.events, (id) => this.injuries[id], this.data.imaging.modalities, this.data.differentials),
      };
    }
  }


  // ---------- Untersuchung (wie Data/Examination.cs) ----------

  function findingApplies(d, injuryId, ctx) {
    const level = ctx.level ? ctx.level(injuryId) : 0;
    if (level < d.minLevel - 1e-9 || level > d.maxLevel + 1e-9) return false;
    if ((ctx.lost ? ctx.lost(injuryId) : 0) < d.minLost_mL) return false;
    if (ctx.bodyLoss < d.minBodyLoss || ctx.bodyLoss > d.maxBodyLoss) return false;
    const first = (prefix) => { const e = (ctx.events || []).find((x) => x.tag && x.tag.startsWith(prefix)); return e ? e.time : null; };
    if (d.requiresTag) { const t = first(d.requiresTag); if (t === null || ctx.time - t < d.requiresTagDelay_s) return false; }
    if (d.untilTag) { const t = first(d.untilTag); if (t !== null && ctx.time - t >= (d.untilTagDelay_s || 0)) return false; }
    return true;
  }

  function examFindings(region, scenario, getInjury, normal, ctx) {
    const findings = [];
    for (const si of scenario.injuries) {
      if (si.onsetTime_s > ctx.time) continue;
      const def = getInjury(si.injuryId);
      if (def.region !== region) continue;
      findings.push(...(def.clinicalFindings || []));
      for (const d of def.dynamicFindings || []) if (findingApplies(d, def.id, ctx)) findings.push(d.text);
    }
    if (!findings.length && normal) {
      const r = normal.regions.find((x) => x.region === region);
      if (r) findings.push(...r.normal);
    }
    return findings;
  }

  // ---------- Diagnose-Modus (wie Data/DiagnosisEvaluation.cs) ----------

  function evaluateDiagnoses(actual, events, getInjury, modalities, differentials) {
    const suspected = new Map();
    for (const e of events) {
      if (!e.tag) continue;
      if (e.tag.startsWith("diagnosis:")) { const id = e.tag.slice(10); if (!suspected.has(id)) suspected.set(id, e.time); }
      else if (e.tag.startsWith("diagnosis-retracted:")) suspected.delete(e.tag.slice(20));
    }
    const tags = new Set(events.filter((e) => e.tag).map((e) => e.tag));
    const results = [], actualIds = new Set();
    for (const si of actual) {
      if (actualIds.has(si.injuryId)) continue;
      actualIds.add(si.injuryId);
      const def = getInjury(si.injuryId);
      const shownBy = new Set((def.imaging || []).map((f) => f.modality));
      const hit = suspected.has(si.injuryId);
      results.push({
        injuryId: def.id, name: def.name, region: def.region, outcome: hit ? "Correct" : "Missed",
        time: hit ? suspected.get(si.injuryId) : null, onset: si.onsetTime_s,
        examined: tags.has("exam:" + def.region),
        imagingShown: modalities.some((m) => m.covers.some((c) => shownBy.has(c)) && tags.has("result:Imaging:" + m.id)),
        clinicalOnly: shownBy.size === 0, isDifferential: false, against: [],
      });
    }
    for (const [id, time] of suspected) {
      if (actualIds.has(id)) continue;
      const diff = differentials && differentials.differentials.find((d) => d.id === id);
      if (diff) {
        const specific = diff.against.filter((x) => x.injuryId && actualIds.has(x.injuryId)).map((x) => x.text);
        results.push({ injuryId: id, name: diff.name, region: diff.region, outcome: "FalsePositive", time, onset: 0, examined: false, imagingShown: false, clinicalOnly: false,
          isDifferential: true, against: specific.length ? specific : diff.against.filter((x) => !x.injuryId).map((x) => x.text) });
        continue;
      }
      const def = getInjury(id);
      const typical = (def.clinicalFindings || []).concat((def.dynamicFindings || [])
        .filter((d) => !d.requiresTag && d.minLevel <= 0 && d.minLost_mL <= 0).map((d) => d.text)).slice(0, 2);
      results.push({ injuryId: id, name: def.name, region: def.region, outcome: "FalsePositive", time, onset: 0, examined: false, imagingShown: false, clinicalOnly: false,
        isDifferential: false, against: typical.length ? ["Typische Befunde fehlten: " + typical.join("; ") + "."] : [] });
    }
    return results;
  }

  // ---------- Unfallmechanismus → Zufallsszenario (wie Data/ScenarioGenerator.cs) ----------

  /** Mulberry32 — identisch zu SeededRandom in C#, damit ein Fall-Code überall dasselbe Szenario ergibt. */
  function seededRandom(seed) {
    let state = seed >>> 0;
    const next = () => {
      state = (state + 0x6D2B79F5) >>> 0;
      let t = state;
      t = Math.imul(t ^ (t >>> 15), t | 1) >>> 0;
      t = (t ^ (t + Math.imul(t ^ (t >>> 7), t | 61))) >>> 0;
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
    return { next, range: (min, max) => min + next() * (max - min) };
  }

  function generateScenario(data, mechanismId, seed) {
    const db = data.mechanisms;
    const mech = db.mechanisms.find((m) => m.id === mechanismId);
    if (!mech) throw new Error(`Mechanismus '${mechanismId}' nicht gefunden`);
    const defs = Object.fromEntries(data.injuries.injuries.map((d) => [d.id, d]));
    const rng = seededRandom(seed), a = db.anthropometry;
    const R = (v) => Math.floor(v + 0.5), round2 = (v) => R(v * 100) / 100;
    const conflicts = (chosen, id) => db.exclusiveGroups.some((g) => g.injuryIds.includes(id) && chosen.some((si) => g.injuryIds.includes(si.injuryId)));
    const relevant = (list) => list.some((si) => defs[si.injuryId].effects.length > 0);

    const male = rng.next() < mech.maleShare;
    const age = R(rng.range(mech.ageMin, mech.ageMax));
    const weight = R(male ? rng.range(a.maleWeightMin_kg, a.maleWeightMax_kg) : rng.range(a.femaleWeightMin_kg, a.femaleWeightMax_kg));
    const height = R(male ? rng.range(a.maleHeightMin_cm, a.maleHeightMax_cm) : rng.range(a.femaleHeightMin_cm, a.femaleHeightMax_cm));
    const betaBlocker = rng.next() < a.betaBlockerShare && age >= a.betaBlockerMinAge;
    const unrestrained = rng.next() < mech.unrestrainedShare;
    const speed = R(rng.range(mech.speedMin, mech.speedMax) / 5) * 5;
    const fallHeight = R(rng.range(mech.heightMin, mech.heightMax));
    const rescue = R(rng.range(mech.rescueMin, mech.rescueMax) / 5) * 5;

    let chosen = [];
    for (let attempt = 0; attempt < 50; attempt++) {
      chosen = [];
      for (const c of mech.injuries) {
        let p = c.probability;
        if (unrestrained) for (const f of mech.unrestrainedMultipliers) if (f.injuryId === c.injuryId) p *= f.factor;
        const pick = rng.next(), sev = rng.range(c.severityMin, c.severityMax), onset = rng.range(c.onsetMin_s, c.onsetMax_s);
        if (pick >= Math.min(1, p) || conflicts(chosen, c.injuryId)) continue;
        chosen.push({ injuryId: c.injuryId, severity: round2(sev), onsetTime_s: R(onset) });
      }
      if (relevant(chosen)) break;
    }
    if (!relevant(chosen)) {
      const fb = mech.injuries.filter((c) => defs[c.injuryId].effects.length > 0 && !conflicts(chosen, c.injuryId))
        .reduce((best, c) => (!best || c.probability > best.probability ? c : best), null);
      chosen.push({ injuryId: fb.injuryId, severity: round2((fb.severityMin + fb.severityMax) / 2), onsetTime_s: fb.onsetMin_s });
    }

    let rate = 0;
    for (const si of chosen) for (const e of defs[si.injuryId].effects)
      if (e.effectType === "Hemorrhage" && si.onsetTime_s <= 0) rate += e.baseRate_mL_min * si.severity;
    const ph = db.prehospital;
    const loss = R(Math.min(ph.maxLoss_mL, rate * rescue * ph.lossFactor) / ph.roundTo_mL) * ph.roundTo_mL;

    const criteria = [], ids = new Set();
    for (const cr of db.baseCriteria.concat(...chosen.map((si) => defs[si.injuryId].criteria || [])))
      if (!ids.has(cr.id)) { ids.add(cr.id); criteria.push(cr); }

    let description = mech.descriptionTemplate
      .split("{age}").join(String(age)).split("{r}").join(male ? "r" : "").split("{in}").join(male ? "" : "in")
      .split("{driver}").join(male ? "Fahrer" : "Fahrerin").split("{belt}").join(unrestrained ? "nicht angeschnallt" : "angeschnallt")
      .split("{speed}").join(String(speed)).split("{height}").join(String(fallHeight)).split("{rescue}").join(String(rescue));
    if (loss >= ph.reportThreshold_mL) description += ` Präklinisch geschätzter Blutverlust ca. ${loss} mL.`;
    if (betaBlocker) description += " Dauermedikation: Betablocker.";

    return {
      id: `zufall_${mech.id}_${seed}`, title: `Zufall: ${mech.label}`, description, mechanism: mech.label,
      patient: { sex: male ? "male" : "female", age, weight_kg: weight, height_cm: height, betaBlocker, initialBloodLoss_mL: loss },
      injuries: chosen, learningGoals: db.learningGoals,
      expectedCourse: "Verletzungen: " + chosen.map((si) => defs[si.injuryId].name).join(", ") + ".",
      defaultTimeScale: 1, assessment: criteria, generated: true, seed,
    };
  }

  // ---------- Sichtung beim MANV (wie Data/Triage.cs, mSTaRT) ----------
  const triageRank = (c) => (c === "T1" ? 3 : c === "T2" ? 2 : c === "T3" ? 1 : 0);
  function triageCompare(chosen, ref) { return chosen === ref ? "richtig" : triageRank(chosen) > triageRank(ref) ? "Übertriage" : "Untertriage"; }

  function triageAssess(data, s, r, label) {
    const defs = Object.fromEntries(data.injuries.injuries.map((d) => [d.id, d]));
    const R = (v) => Math.floor(v + 0.5);
    const e = new MockEngine(1, "Textbook");
    e.initialize(s.patient);
    const pending = s.injuries.slice(), observe = 1.0;
    for (let step = 0; step < 10; step++) {
      const t = e.current.time;
      for (let i = pending.length - 1; i >= 0; i--) {
        const si = pending[i];
        if (si.onsetTime_s > t) continue;
        for (const x of defs[si.injuryId].effects) e.applyInjury({ injuryId: si.injuryId, effect: x.effectType, compartment: x.compartment, severity: si.severity,
          baseRate_mL_min: x.baseRate_mL_min, maxTotalLoss_mL: x.maxTotalLoss_mL, lesion: x.lesion || "", progressionRate_per_min: x.progressionRate_per_min, initialLevel: x.initialLevel || 0 });
        pending.splice(i, 1);
      }
      e.advance(0.1);
    }
    const v = e.current, arrest = !!v.arrest;
    const active = s.injuries.filter((si) => si.onsetTime_s <= observe).map((si) => defs[si.injuryId]);
    const c = {
      label, scenario: s,
      rr: arrest ? 0 : R(v.rr), hr: arrest ? 0 : R(v.hr), sbp: arrest ? 0 : R(v.sbp), gcs: arrest ? 3 : v.gcs, spo2: arrest ? 0 : R(v.spo2),
      maxAis: Math.max(0, ...s.injuries.map((si) => defs[si.injuryId].aisSeverity)), hasDelayed: s.injuries.some((si) => si.onsetTime_s > observe), findings: [],
    };
    const legs = active.some((d) => (r.nonAmbulatoryRegions || []).includes(d.region) || (r.nonAmbulatoryMinAis > 0 && d.aisSeverity >= r.nonAmbulatoryMinAis));
    c.breathing = !arrest && c.rr > 0;
    c.radialPulse = !arrest && c.sbp >= r.radialPulseMinSbp;
    c.followsCommands = !arrest && c.gcs >= r.followsCommandsMinGcs;
    c.walks = !arrest && c.gcs >= r.walkMinGcs && c.sbp >= r.walkMinSbp && c.spo2 >= r.walkMinSpo2 && c.rr <= r.rrRedAbove && !legs;
    for (const d of active) if (d.clinicalFindings && d.clinicalFindings.length && c.findings.length < 3) c.findings.push(d.clinicalFindings[0]);
    if (c.walks) { c.category = "T3"; c.reason = "gehfähig"; }
    else if (!c.breathing) { c.category = "T4"; c.reason = "keine Atmung nach Freimachen der Atemwege"; }
    else if (c.rr > r.rrRedAbove) { c.category = "T1"; c.reason = `Atemfrequenz ${c.rr}/min (> ${r.rrRedAbove})`; }
    else if (!c.radialPulse) { c.category = "T1"; c.reason = "Radialispuls nicht tastbar"; }
    else if (!c.followsCommands) { c.category = "T1"; c.reason = "befolgt keine Aufforderungen"; }
    else { c.category = "T2"; c.reason = "nicht gehfähig, Atmung, Puls und Bewusstsein ausreichend"; }
    return c;
  }

  /** Lage mit mehreren Verletzten (wie Triage.Incident). */
  function triageIncident(data, tf, seed) {
    const inc = tf.incident, db = data.mechanisms;
    const defs = Object.fromEntries(data.injuries.injuries.map((d) => [d.id, d]));
    const list = [];
    for (let i = 0; i < inc.mechanisms.length; i++) list.push(generateScenario(data, inc.mechanisms[i], (seed + 7919 * (i + 1)) >>> 0));
    const rng = seededRandom((seed ^ 0x9E3779B9) >>> 0);
    const R = (v) => Math.floor(v + 0.5), round2 = (v) => R(v * 100) / 100;
    for (let k = 0; k < inc.minorCount; k++) {
      const s = generateScenario(data, inc.mechanisms[k % inc.mechanisms.length], (seed + 104729 * (k + 1)) >>> 0);
      const pick = inc.minor[Math.floor(rng.next() * inc.minor.length)];
      const sev = round2(rng.range(pick.severityMin, pick.severityMax));
      s.injuries = [{ injuryId: pick.injuryId, severity: sev, onsetTime_s: 0 }];
      s.patient.initialBloodLoss_mL = 0;
      s.description = `${inc.label}: beteiligte Person, an der Unfallstelle angetroffen.`;
      s.expectedCourse = "Verletzungen: " + defs[pick.injuryId].name + ".";
      const crit = [], ids = new Set();
      for (const cr of db.baseCriteria.concat(...s.injuries.map((si) => defs[si.injuryId].criteria || [])))
        if (!ids.has(cr.id)) { ids.add(cr.id); crit.push(cr); }
      s.assessment = crit;
      list.push(s);
    }
    for (let i = list.length - 1; i > 0; i--) {
      const j = Math.floor(rng.next() * (i + 1));
      const tmp = list[i]; list[i] = list[j]; list[j] = tmp;
    }
    return list.map((s, i) => {
      s.id = `manv_${seed}_${i + 1}`; s.title = `MANV: Person ${i + 1}`;
      return triageAssess(data, s, tf.rules, `Person ${i + 1}`);
    });
  }

  const api = { triageAssess, triageIncident, triageCompare, triageRank, Body, LeanDosedDrugs, coachTip, coachStrategy, coachCautions, coachStatus, COACH_PHASE_NAMES, NibpCycle, monitorAlarms, perfusionIndex, spo2Valid, ALARM_LIMITS, formatDose, doseUsual, doseClamp, examFindings, evaluateDiagnoses, seededRandom, generateScenario, BloodGas, bloodGasReport, MockEngine, Simulation, StateWatcher, evaluate, Shock, LossPoints, clock, de1, shockClass };
  if (typeof module !== "undefined" && module.exports) module.exports = api;
  else root.NotfallEngine = api;
})(typeof window !== "undefined" ? window : globalThis);
