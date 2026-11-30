import AppKit
import CoreGraphics
import Foundation

let scriptDir = URL(fileURLWithPath: CommandLine.arguments[0]).deletingLastPathComponent()
let repoRoot = scriptDir.deletingLastPathComponent().deletingLastPathComponent()
let outDir = repoRoot
    .appendingPathComponent("mixed_reality/Assets/Art/Textures/Hallway", isDirectory: true)

try FileManager.default.createDirectory(at: outDir, withIntermediateDirectories: true)

func color(_ hex: UInt32, alpha: CGFloat = 1.0) -> NSColor {
    let r = CGFloat((hex >> 16) & 0xFF) / 255.0
    let g = CGFloat((hex >> 8) & 0xFF) / 255.0
    let b = CGFloat(hex & 0xFF) / 255.0
    return NSColor(srgbRed: r, green: g, blue: b, alpha: alpha)
}

func makeContext(width: Int, height: Int) -> (NSBitmapImageRep, NSGraphicsContext, CGContext) {
    let rep = NSBitmapImageRep(
        bitmapDataPlanes: nil,
        pixelsWide: width,
        pixelsHigh: height,
        bitsPerSample: 8,
        samplesPerPixel: 4,
        hasAlpha: true,
        isPlanar: false,
        colorSpaceName: .deviceRGB,
        bytesPerRow: width * 4,
        bitsPerPixel: 32
    )!
    rep.size = NSSize(width: width, height: height)
    let cg = CGContext(
        data: rep.bitmapData,
        width: width,
        height: height,
        bitsPerComponent: 8,
        bytesPerRow: rep.bytesPerRow,
        space: CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue
    )!
    cg.translateBy(x: 0, y: CGFloat(height))
    cg.scaleBy(x: 1, y: -1)
    let nsCtx = NSGraphicsContext(cgContext: cg, flipped: true)
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = nsCtx
    return (rep, nsCtx, cg)
}

func savePNG(_ rep: NSBitmapImageRep, filename: String) throws {
    NSGraphicsContext.restoreGraphicsState()
    guard let data = rep.representation(using: .png, properties: [:]) else {
        throw NSError(domain: "TextureGen", code: 1, userInfo: [NSLocalizedDescriptionKey: "Failed to encode \(filename)"])
    }
    let url = outDir.appendingPathComponent(filename)
    try data.write(to: url)
    print("Generated: \(url.path) (\(rep.pixelsWide)x\(rep.pixelsHigh), \(data.count) bytes)")
}

func drawText(_ text: String, in rect: CGRect, font: NSFont, color: NSColor, alignment: NSTextAlignment = .left, lineSpacing: CGFloat = 4) -> CGFloat {
    let style = NSMutableParagraphStyle()
    style.alignment = alignment
    style.lineSpacing = lineSpacing
    style.lineBreakMode = .byWordWrapping
    let attrs: [NSAttributedString.Key: Any] = [
        .font: font,
        .foregroundColor: color,
        .paragraphStyle: style,
    ]
    let attrStr = NSAttributedString(string: text, attributes: attrs)
    let measured = attrStr.boundingRect(with: NSSize(width: rect.width, height: rect.height), options: [.usesLineFragmentOrigin, .usesFontLeading])
    attrStr.draw(with: rect, options: [.usesLineFragmentOrigin, .usesFontLeading])
    return ceil(measured.height)
}

func addPaperGrain(cg: CGContext, width: Int, height: Int, seed: UInt64, strength: CGFloat = 0.03) {
    var s = seed
    func nextFloat() -> CGFloat {
        s = s &* 6364136223846793005 &+ 1442695040888963407
        return CGFloat((s >> 33) & 0xFFFF) / 65535.0
    }
    let step = 3
    for y in stride(from: 0, to: height, by: step) {
        for x in stride(from: 0, to: width, by: step) {
            let n = nextFloat()
            let c = n > 0.5 ? NSColor(white: 1.0, alpha: strength * (n - 0.5) * 2.0)
                            : NSColor(white: 0.0, alpha: strength * (0.5 - n) * 2.0)
            cg.setFillColor(c.cgColor)
            cg.fill(CGRect(x: x, y: y, width: step, height: step))
        }
    }
}

func generateAffiche(filename: String, label: String, title: String, intro: String, bullets: [String], italicLine: String?, footer: String, seed: UInt64) throws {
    let w = 1108, h = 800
    let (rep, _, cg) = makeContext(width: w, height: h)

    // Cool off-white / slate-grey paper
    cg.setFillColor(color(0xDCE2E8).cgColor)
    cg.fill(CGRect(x: 0, y: 0, width: w, height: h))
    addPaperGrain(cg: cg, width: w, height: h, seed: seed, strength: 0.028)

    // Subtle outer border
    cg.setStrokeColor(color(0xB8C3CE).cgColor)
    cg.setLineWidth(4)
    cg.stroke(CGRect(x: 24, y: 24, width: w - 48, height: h - 48))

    // Muted steel-blue left accent bar
    let accentColor = color(0x435E73)
    cg.setFillColor(accentColor.cgColor)
    cg.fill(CGRect(x: 56, y: 56, width: 12, height: h - 112))

    let x: CGFloat = 96
    let contentW: CGFloat = CGFloat(w) - x - 72
    var y: CGFloat = 62

    // Top label
    let labelFont = NSFont.systemFont(ofSize: 20, weight: .semibold)
    let labelH = drawText(label, in: CGRect(x: x, y: y, width: contentW, height: 40), font: labelFont, color: accentColor)
    y += labelH + 14

    // Divider line
    cg.setFillColor(color(0x9BAAB8).cgColor)
    cg.fill(CGRect(x: x, y: y, width: contentW, height: 2))
    y += 26

    // Title
    let titleFont = NSFont.systemFont(ofSize: 40, weight: .bold)
    let titleColor = color(0x1B232B)
    let titleH = drawText(title, in: CGRect(x: x, y: y, width: contentW, height: 140), font: titleFont, color: titleColor, lineSpacing: 4)
    y += titleH + 24

    // Intro
    let bodyFont = NSFont.systemFont(ofSize: 26, weight: .regular)
    let bodyColor = color(0x27323D)
    let introH = drawText(intro, in: CGRect(x: x, y: y, width: contentW, height: 130), font: bodyFont, color: bodyColor, lineSpacing: 6)
    y += introH + 26

    // Bullets
    let bulletFont = NSFont.systemFont(ofSize: 25, weight: .medium)
    for b in bullets {
        let bh = drawText(b, in: CGRect(x: x + 8, y: y, width: contentW - 8, height: 100), font: bulletFont, color: titleColor, lineSpacing: 4)
        y += bh + 16
    }

    // Optional italic quote
    if let italic = italicLine {
        y += 22
        let baseItalic = NSFont.systemFont(ofSize: 26, weight: .regular)
        let italicFont = NSFontManager.shared.convert(baseItalic, toHaveTrait: .italicFontMask)
        let ih = drawText(italic, in: CGRect(x: x, y: y, width: contentW, height: 70), font: italicFont, color: accentColor)
        y += ih + 10
    }

    // Footer bar at bottom
    let footerBarH: CGFloat = 76
    let footerRect = CGRect(x: x, y: CGFloat(h) - 56 - footerBarH, width: contentW, height: footerBarH)
    cg.setFillColor(color(0x2E4050).cgColor)
    cg.fill(footerRect)

    let footerFont = NSFont.systemFont(ofSize: 25, weight: .bold)
    let footerTextRect = CGRect(x: footerRect.minX + 24, y: footerRect.minY + 18, width: footerRect.width - 48, height: 50)
    _ = drawText(footer, in: footerTextRect, font: footerFont, color: color(0xEEF3F7), lineSpacing: 2)

    try savePNG(rep, filename: filename)
}

func generateInfoScreen() throws {
    let w = 1280, h = 748
    let (rep, _, cg) = makeContext(width: w, height: h)

    // Deep slate blue background
    cg.setFillColor(color(0x0E1721).cgColor)
    cg.fill(CGRect(x: 0, y: 0, width: w, height: h))

    // Top bar
    cg.setFillColor(color(0x162433).cgColor)
    cg.fill(CGRect(x: 0, y: 0, width: w, height: 86))
    cg.setFillColor(color(0x5C87AD).cgColor)
    cg.fill(CGRect(x: 0, y: 84, width: w, height: 3))

    let headerFont = NSFont.systemFont(ofSize: 28, weight: .bold)
    let accent = color(0x5C87AD)
    let textLight = color(0xAFC3D6)
    let textBright = color(0xDAE6F2)

    _ = drawText("SCHOOLINFO  ·  HOOFDGANG", in: CGRect(x: 42, y: 26, width: 700, height: 44), font: headerFont, color: textBright)
    _ = drawText("08:25", in: CGRect(x: w - 200, y: 26, width: 158, height: 44), font: NSFont.monospacedDigitSystemFont(ofSize: 30, weight: .semibold), color: accent, alignment: .right)

    // Left panel: LESROOSTER VANDAAG
    let leftCard = CGRect(x: 42, y: 120, width: 690, height: 582)
    cg.setFillColor(color(0x162433).cgColor)
    cg.fill(leftCard)
    cg.setStrokeColor(color(0x273D54).cgColor)
    cg.setLineWidth(2)
    cg.stroke(leftCard)

    _ = drawText("LESROOSTER VANDAAG", in: CGRect(x: 72, y: 146, width: 630, height: 36), font: NSFont.systemFont(ofSize: 22, weight: .bold), color: accent)
    cg.setFillColor(color(0x273D54).cgColor)
    cg.fill(CGRect(x: 72, y: 188, width: 630, height: 2))

    let schedule = [
        ("08:30", "Lokaal A — Nederlands"),
        ("10:20", "Lokaal B — Wiskunde"),
        ("12:05", "Refter — Middagpauze"),
        ("13:15", "Computerlokaal — Project"),
        ("15:40", "Einde lesdag")
    ]
    var sy: CGFloat = 216
    for (idx, item) in schedule.enumerated() {
        if idx % 2 == 0 {
            cg.setFillColor(color(0x1B2C3E).cgColor)
            cg.fill(CGRect(x: 68, y: sy - 10, width: 638, height: 74))
        }
        _ = drawText(item.0, in: CGRect(x: 84, y: sy + 8, width: 110, height: 40), font: NSFont.monospacedDigitSystemFont(ofSize: 26, weight: .bold), color: textBright)
        _ = drawText(item.1, in: CGRect(x: 204, y: sy + 8, width: 490, height: 40), font: NSFont.systemFont(ofSize: 25, weight: .medium), color: textLight)
        sy += 90
    }

    // Right panel: MEDEDELINGEN
    let rightCard = CGRect(x: 762, y: 120, width: 476, height: 582)
    cg.setFillColor(color(0x162433).cgColor)
    cg.fill(rightCard)
    cg.setStrokeColor(color(0x273D54).cgColor)
    cg.setLineWidth(2)
    cg.stroke(rightCard)

    _ = drawText("MEDEDELINGEN", in: CGRect(x: 792, y: 146, width: 416, height: 36), font: NSFont.systemFont(ofSize: 22, weight: .bold), color: accent)
    cg.setFillColor(color(0x273D54).cgColor)
    cg.fill(CGRect(x: 792, y: 188, width: 416, height: 2))

    let notices = [
        "Gangen en nooduitgangen vrijhouden.",
        "Kluisjes sluiten na gebruik.",
        "Spreekuur leerlingenbegeleiding: secretariaat."
    ]
    var ny: CGFloat = 222
    for notice in notices {
        cg.setFillColor(accent.cgColor)
        cg.fill(CGRect(x: 792, y: ny + 8, width: 6, height: 58))
        let nh = drawText(notice, in: CGRect(x: 816, y: ny, width: 392, height: 120), font: NSFont.systemFont(ofSize: 24, weight: .regular), color: textLight, lineSpacing: 5)
        ny += max(nh, 68) + 38
    }

    try savePNG(rep, filename: "T_Hall_InfoScreen.png")
}

func generateExitSign() throws {
    let w = 512, h = 256
    let (rep, _, cg) = makeContext(width: w, height: h)

    // Deep emergency exit green
    cg.setFillColor(color(0x0E6B35).cgColor)
    cg.fill(CGRect(x: 0, y: 0, width: w, height: h))

    // Thin white inner frame
    cg.setStrokeColor(NSColor.white.cgColor)
    cg.setLineWidth(8)
    cg.stroke(CGRect(x: 14, y: 14, width: w - 28, height: h - 28))

    // White door rectangle (right side)
    let doorRect = CGRect(x: 205, y: 38, width: 112, height: 180)
    cg.setFillColor(NSColor.white.cgColor)
    cg.fill(doorRect)

    // Green running figure silhouette inside/emerging toward door
    cg.setFillColor(color(0x0E6B35).cgColor)
    // Head
    cg.fillEllipse(in: CGRect(x: 242, y: 54, width: 28, height: 28))
    // Torso
    let torso = CGMutablePath()
    torso.move(to: CGPoint(x: 250, y: 86))
    torso.addLine(to: CGPoint(x: 274, y: 92))
    torso.addLine(to: CGPoint(x: 266, y: 142))
    torso.addLine(to: CGPoint(x: 240, y: 136))
    torso.closeSubpath()
    cg.addPath(torso)
    cg.fillPath()

    cg.setStrokeColor(color(0x0E6B35).cgColor)
    cg.setLineCap(.round)
    cg.setLineJoin(.round)
    // Arms
    cg.setLineWidth(14)
    cg.move(to: CGPoint(x: 222, y: 108))
    cg.addLine(to: CGPoint(x: 256, y: 94))
    cg.addLine(to: CGPoint(x: 294, y: 110))
    cg.strokePath()
    // Legs (running stride toward right)
    cg.setLineWidth(16)
    cg.move(to: CGPoint(x: 254, y: 138))
    cg.addLine(to: CGPoint(x: 282, y: 168))
    cg.addLine(to: CGPoint(x: 298, y: 202))
    cg.strokePath()

    cg.move(to: CGPoint(x: 246, y: 138))
    cg.addLine(to: CGPoint(x: 224, y: 174))
    cg.addLine(to: CGPoint(x: 202, y: 198))
    cg.strokePath()

    // White arrow on the right pointing right
    let arrow = CGMutablePath()
    arrow.move(to: CGPoint(x: 356, y: 114))
    arrow.addLine(to: CGPoint(x: 422, y: 114))
    arrow.addLine(to: CGPoint(x: 396, y: 84))
    arrow.addLine(to: CGPoint(x: 426, y: 84))
    arrow.addLine(to: CGPoint(x: 468, y: 128))
    arrow.addLine(to: CGPoint(x: 426, y: 172))
    arrow.addLine(to: CGPoint(x: 396, y: 172))
    arrow.addLine(to: CGPoint(x: 422, y: 142))
    arrow.addLine(to: CGPoint(x: 356, y: 142))
    arrow.closeSubpath()
    cg.setFillColor(NSColor.white.cgColor)
    cg.addPath(arrow)
    cg.fillPath()

    // Trailing arm and foot extending smoothly outside the doorway on the left
    cg.setStrokeColor(NSColor.white.cgColor)
    cg.setLineCap(.round)
    cg.setLineWidth(14)
    cg.move(to: CGPoint(x: 207, y: 108))
    cg.addLine(to: CGPoint(x: 184, y: 118))
    cg.strokePath()

    cg.setLineWidth(16)
    cg.move(to: CGPoint(x: 207, y: 172))
    cg.addLine(to: CGPoint(x: 182, y: 196))
    cg.strokePath()

    try savePNG(rep, filename: "T_Hall_ExitSign.png")
}

func generateLinoleum() throws {
    let w = 512, h = 512
    var baseBytes = [UInt8](repeating: 0, count: w * h * 4)
    var heightField = [Float](repeating: 0, count: w * h)

    func hash2D(_ x: Int, _ y: Int, _ seed: UInt32) -> Float {
        let wx = ((x % w) + w) % w
        let wy = ((y % h) + h) % h
        var n = UInt32(wx) &* 374761393 &+ UInt32(wy) &* 668265263 &+ seed &* 1442695041
        n = (n ^ (n >> 13)) &* 1274126177
        n = n ^ (n >> 16)
        return Float(n & 0xFFFF) / 65535.0
    }

    // Cool desaturated grey-green/blue school linoleum matching M_Floor_Linoleum mood
    let baseR: Float = 132.0
    let baseG: Float = 144.0
    let baseB: Float = 146.0

    for y in 0..<h {
        for x in 0..<w {
            // Smooth multi-scale mottle (tileable every 512 px)
            let coarse = hash2D(x / 8, y / 8, 11) * 0.5 + hash2D((x + 4) / 8, (y + 4) / 8, 17) * 0.5
            let fine = hash2D(x / 2, y / 2, 23)
            let micro = hash2D(x, y, 37)

            var r = baseR + (coarse - 0.5) * 14.0 + (fine - 0.5) * 10.0
            var g = baseG + (coarse - 0.5) * 14.0 + (fine - 0.5) * 10.0
            var b = baseB + (coarse - 0.5) * 16.0 + (fine - 0.5) * 10.0
            var hVal: Float = (coarse - 0.5) * 0.25 + (fine - 0.5) * 0.2

            // Characteristic linoleum speckles
            if micro > 0.94 {
                r += 22; g += 24; b += 25
                hVal += 0.25
            } else if micro < 0.06 {
                r -= 22; g -= 22; b -= 20
                hVal -= 0.25
            }

            // 2x2 tile seams -> 0.5m tiles at 1 UV = 1m
            let seamX = min(x % 256, 256 - (x % 256))
            let seamY = min(y % 256, 256 - (y % 256))
            let seamDist = min(seamX, seamY)
            if seamDist <= 1 {
                let factor: Float = seamDist == 0 ? 0.62 : 0.80
                r *= factor
                g *= factor
                b *= factor
                hVal -= seamDist == 0 ? 0.85 : 0.45
            }

            let idx = (y * w + x) * 4
            baseBytes[idx + 0] = UInt8(max(0, min(255, Int(r))))
            baseBytes[idx + 1] = UInt8(max(0, min(255, Int(g))))
            baseBytes[idx + 2] = UInt8(max(0, min(255, Int(b))))
            baseBytes[idx + 3] = 255
            heightField[y * w + x] = hVal
        }
    }

    let baseRep = NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h,
        bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
        colorSpaceName: .deviceRGB, bytesPerRow: w * 4, bitsPerPixel: 32
    )!
    memcpy(baseRep.bitmapData!, baseBytes, baseBytes.count)
    let baseData = baseRep.representation(using: .png, properties: [:])!
    let baseUrl = outDir.appendingPathComponent("T_Hall_Linoleum_BaseColor.png")
    try baseData.write(to: baseUrl)
    print("Generated: \(baseUrl.path) (\(w)x\(h), \(baseData.count) bytes)")

    // Tangent-space normal map from heightField
    var normBytes = [UInt8](repeating: 0, count: w * h * 4)
    let strength: Float = 1.6
    for y in 0..<h {
        let ym = (y - 1 + h) % h
        let yp = (y + 1) % h
        for x in 0..<w {
            let xm = (x - 1 + w) % w
            let xp = (x + 1) % w
            let dx = (heightField[y * w + xp] - heightField[y * w + xm]) * strength
            let dy = (heightField[yp * w + x] - heightField[ym * w + x]) * strength
            var nx = -dx
            var ny = dy
            var nz: Float = 1.0
            let len = sqrt(nx * nx + ny * ny + nz * nz)
            nx /= len; ny /= len; nz /= len
            let idx = (y * w + x) * 4
            normBytes[idx + 0] = UInt8(max(0, min(255, Int((nx * 0.5 + 0.5) * 255.0))))
            normBytes[idx + 1] = UInt8(max(0, min(255, Int((ny * 0.5 + 0.5) * 255.0))))
            normBytes[idx + 2] = UInt8(max(0, min(255, Int((nz * 0.5 + 0.5) * 255.0))))
            normBytes[idx + 3] = 255
        }
    }

    let normRep = NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h,
        bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
        colorSpaceName: .deviceRGB, bytesPerRow: w * 4, bitsPerPixel: 32
    )!
    memcpy(normRep.bitmapData!, normBytes, normBytes.count)
    let normData = normRep.representation(using: .png, properties: [:])!
    let normUrl = outDir.appendingPathComponent("T_Hall_Linoleum_Normal.png")
    try normData.write(to: normUrl)
    print("Generated: \(normUrl.path) (\(w)x\(h), \(normData.count) bytes)")
}

try generateAffiche(
    filename: "T_Hall_Affiche1.png",
    label: "DE LEGE SCHOOLGANG  ·  VERMOEIDHEID",
    title: "VERMOEIDHEID IS MEER DAN GEWOON MOE ZIJN",
    intro: "Bij depressie voel je je vaak uitgeput, zelfs na een goede nacht.",
    bullets: [
        "•  Je hebt minder energie, zelfs voor kleine dingen.",
        "•  Je hoofd voelt zwaar en je motivatie is laag.",
        "•  Zelfs leuke dingen kosten veel moeite."
    ],
    italicLine: "Het is niet luiheid. Het is een symptoom.",
    footer: "Kijk verder dan wat je ziet.",
    seed: 101
)

try generateAffiche(
    filename: "T_Hall_Affiche5.png",
    label: "DE GANG ZONDER UITGANG  ·  MOTIVATIE",
    title: "JE HEBT NERGENS MEER ZIN IN",
    intro: "Bij depressie verlies je vaak interesse in dingen die je vroeger leuk vond, zelfs in school, vrienden of hobby's.",
    bullets: [
        "•  Dingen die je vroeger leuk vond, voelen nu leeg.",
        "•  Je hebt moeite om motivatie te vinden.",
        "•  Dat betekent niet dat je zwak bent."
    ],
    italicLine: nil,
    footer: "Het is oké om het moeilijk te hebben. Hulp zoeken is een teken van kracht.",
    seed: 505
)

try generateInfoScreen()
try generateExitSign()
try generateLinoleum()
