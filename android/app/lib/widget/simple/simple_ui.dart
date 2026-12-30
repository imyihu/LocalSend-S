import 'dart:math' as math;

import 'package:flutter/material.dart';

/// Design tokens of the "简约版" desktop design, shared by all Android pages.
class SimpleColors {
  static const primary = Color(0xFF0B988F);
  static const text = Color(0xFF1A1A1A);
  static const textBody = Color(0xFF3C3C40);
  static const textSub = Color(0xFF8C8C92);
  static const border = Color(0xFFE3E3E6);
  static const borderSoft = Color(0xFFE7E7EA);
  static const divider = Color(0xFFF0F0F1);
  static const fill = Color(0xFFF4F4F5);
  static const fillSoft = Color(0xFFFBFBFC);
  static const green = Color(0xFF22A06B);
}

class SimpleText {
  static const pageTitle = TextStyle(fontSize: 22, fontWeight: FontWeight.w700, color: SimpleColors.text, height: 1.2, letterSpacing: -0.2);
  static const pageSubtitle = TextStyle(fontSize: 12.5, color: SimpleColors.textSub, height: 1.4);
  static const sectionLabel = TextStyle(fontSize: 11.5, fontWeight: FontWeight.w600, color: SimpleColors.textSub, letterSpacing: 0.3);
  static const cardTitle = TextStyle(fontSize: 13.5, fontWeight: FontWeight.w600, color: SimpleColors.text, height: 1.3);
  static const rowTitle = TextStyle(fontSize: 13.5, color: SimpleColors.textBody, height: 1.2);
  static const rowDesc = TextStyle(fontSize: 11.5, color: SimpleColors.textSub, height: 1.3);
  static const button = TextStyle(fontSize: 13, color: SimpleColors.textBody, height: 1.0);
  static const buttonPrimary = TextStyle(fontSize: 13, fontWeight: FontWeight.w500, color: Colors.white, height: 1.0);
}

/// Horizontal padding used by every page, so that all cards line up in one optical grid.
const double kPagePaddingH = 16;

/// Hairline frame painted in device pixels: every side is exactly the same
/// thickness and lands on the physical pixel grid, so the outline never looks
/// half-rendered or uneven the way a plain `Border.all(width: 1)` does.
class SimpleHairlineFrame extends StatelessWidget {
  final Widget child;
  final double radius;
  final Color color;

  const SimpleHairlineFrame({
    required this.child,
    this.radius = 10,
    this.color = SimpleColors.border,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    return CustomPaint(
      foregroundPainter: _HairlinePainter(
        color: color,
        radius: radius,
        dpr: MediaQuery.devicePixelRatioOf(context),
      ),
      child: child,
    );
  }
}

class _HairlinePainter extends CustomPainter {
  final Color color;
  final double radius;
  final double dpr;

  _HairlinePainter({required this.color, required this.radius, required this.dpr});

  @override
  void paint(Canvas canvas, Size size) {
    final matrix = canvas.getTransform();
    final originX = matrix[12];
    final originY = matrix[13];
    // Snap a local coordinate (relative to the widget) onto the physical pixel grid.
    double snap(double local, double originPx) => ((originPx + local) * dpr).roundToDouble() / dpr - originPx;

    // Always an integer number of physical pixels, at least 2 so it stays visible.
    final thicknessPx = math.max(2.0, (1.0 * dpr).roundToDouble());
    final half = thicknessPx / 2 / dpr;

    final rect = Rect.fromLTRB(
      snap(0, originX) + half,
      snap(0, originY) + half,
      snap(size.width, originX) - half,
      snap(size.height, originY) - half,
    );
    if (rect.width <= 0 || rect.height <= 0) {
      return;
    }
    final paint = Paint()
      ..color = color
      ..style = PaintingStyle.stroke
      ..strokeWidth = thicknessPx / dpr
      ..isAntiAlias = true;
    canvas.drawRRect(RRect.fromRectAndRadius(rect, Radius.circular(math.max(0, radius - half))), paint);
  }

  @override
  bool shouldRepaint(covariant _HairlinePainter oldDelegate) {
    return oldDelegate.color != color || oldDelegate.radius != radius || oldDelegate.dpr != dpr;
  }
}

/// Page header: bold title, one-line gray subtitle, optional trailing widget.
class SimplePageHeader extends StatelessWidget {
  final String title;
  final String? subtitle;
  final Widget? trailing;

  /// Sits inline right after the title, on the same line.
  final Widget? titleTrailing;

  const SimplePageHeader({
    required this.title,
    this.subtitle,
    this.trailing,
    this.titleTrailing,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 16),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Expanded(
            child: Padding(
              // Nudge the block up by half of one pixel row: CJK glyph ink sits
              // slightly below the centre of the font's line box.
              padding: const EdgeInsets.only(bottom: 1),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.center,
                    children: [
                      Text(title, style: SimpleText.pageTitle),
                      if (titleTrailing != null) ...[
                        const SizedBox(width: 10),
                        titleTrailing!,
                      ],
                    ],
                  ),
                  if (subtitle != null) ...[
                    const SizedBox(height: 5),
                    Text(subtitle!, style: SimpleText.pageSubtitle),
                  ],
                ],
              ),
            ),
          ),
          if (trailing != null) ...[
            const SizedBox(width: 12),
            Padding(padding: const EdgeInsets.only(top: 2), child: trailing!),
          ],
        ],
      ),
    );
  }
}

/// White card with a device-pixel hairline border and 10px radius.
class SimpleCard extends StatelessWidget {
  final Widget child;
  final EdgeInsets padding;
  final VoidCallback? onTap;
  final Color borderColor;

  const SimpleCard({
    required this.child,
    this.padding = const EdgeInsets.all(16),
    this.onTap,
    this.borderColor = SimpleColors.border,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    return SimpleHairlineFrame(
      color: borderColor,
      child: Container(
        decoration: BoxDecoration(
          color: Colors.white,
          borderRadius: BorderRadius.circular(10),
        ),
        clipBehavior: Clip.antiAlias,
        child: Material(
          color: Colors.white,
          child: InkWell(
            onTap: onTap,
            child: Padding(padding: padding, child: child),
          ),
        ),
      ),
    );
  }
}

/// Card used for settings groups: small gray label on top, rows separated by hairlines.
class SimpleSectionCard extends StatelessWidget {
  final String? label;
  final List<Widget> rows;

  const SimpleSectionCard({
    required this.rows,
    this.label,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    final children = <Widget>[];
    for (var i = 0; i < rows.length; i++) {
      if (i > 0) {
        children.add(const Divider(height: 1, thickness: 1, color: SimpleColors.divider));
      }
      children.add(rows[i]);
    }
    return SimpleCard(
      padding: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (label != null) ...[
              Padding(
                padding: const EdgeInsets.only(top: 6),
                child: Text(label!, style: SimpleText.sectionLabel),
              ),
              const SizedBox(height: 6),
            ],
            ...children,
          ],
        ),
      ),
    );
  }
}

/// A settings row: label (+ optional description) on the left, control on the right.
///
/// Every row has a fixed height, so the hairlines between rows are evenly spaced
/// no matter whether the trailing control is a switch, a button or a dropdown.
class SimpleRow extends StatelessWidget {
  final String title;
  final String? description;
  final Widget? trailing;
  final VoidCallback? onTap;

  /// Overrides the default row title style, e.g. for a bold device name.
  final TextStyle? titleStyle;

  /// Height of a one-line row.
  static const double height = 46;

  /// Height of a row that carries a description line.
  static const double heightWithDescription = 62;

  const SimpleRow({
    required this.title,
    this.description,
    this.trailing,
    this.onTap,
    this.titleStyle,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    final content = SizedBox(
      height: description == null ? height : heightWithDescription,
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Expanded(
            child: Padding(
              padding: const EdgeInsets.only(bottom: 1),
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(title, style: titleStyle ?? SimpleText.rowTitle, maxLines: 1, overflow: TextOverflow.ellipsis),
                  if (description != null) ...[
                    const SizedBox(height: 3),
                    Text(description!, style: SimpleText.rowDesc, maxLines: 2, overflow: TextOverflow.ellipsis),
                  ],
                ],
              ),
            ),
          ),
          if (trailing != null) ...[
            const SizedBox(width: 10),
            trailing!,
          ],
        ],
      ),
    );
    if (onTap == null) {
      return content;
    }
    return InkWell(
      onTap: onTap,
      splashColor: Colors.transparent,
      highlightColor: const Color(0x08000000),
      child: content,
    );
  }
}

/// Gray pill button, like the secondary buttons of the desktop version.
class SimpleGhostButton extends StatelessWidget {
  final String label;
  final IconData? icon;
  final VoidCallback? onTap;

  /// Caps the label width and ellipsis it, for buttons sitting in a fixed slot.
  final double? maxLabelWidth;

  /// `false` drops the gray fill and keeps only the label.
  final bool filled;

  const SimpleGhostButton({
    required this.label,
    this.onTap,
    this.icon,
    this.maxLabelWidth,
    this.filled = true,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    final enabled = onTap != null;
    return Material(
      color: filled ? SimpleColors.fill : Colors.transparent,
      borderRadius: BorderRadius.circular(8),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(8),
        child: SizedBox(
          height: 34,
          child: Padding(
            padding: EdgeInsets.symmetric(horizontal: filled ? 12 : 2),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              mainAxisAlignment: MainAxisAlignment.center,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                if (icon != null) ...[
                  Icon(icon, size: 16, color: enabled ? SimpleColors.textBody : SimpleColors.textSub),
                  const SizedBox(width: 6),
                ],
                Padding(
                  padding: const EdgeInsets.only(bottom: 1),
                  child: ConstrainedBox(
                    constraints: BoxConstraints(maxWidth: maxLabelWidth ?? double.infinity),
                    child: Text(
                      label,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: enabled ? SimpleText.button : SimpleText.button.copyWith(color: SimpleColors.textSub),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// Teal primary button, like the desktop "发送" button.
class SimplePrimaryButton extends StatelessWidget {
  final String label;
  final IconData? icon;
  final VoidCallback? onTap;

  const SimplePrimaryButton({
    required this.label,
    this.onTap,
    this.icon,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    final enabled = onTap != null;
    return Material(
      color: enabled ? SimpleColors.primary : SimpleColors.primary.withValues(alpha: 0.35),
      borderRadius: BorderRadius.circular(8),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(8),
        child: SizedBox(
          height: 34,
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              mainAxisAlignment: MainAxisAlignment.center,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                if (icon != null) ...[
                  Icon(icon, size: 16, color: Colors.white),
                  const SizedBox(width: 6),
                ],
                Padding(
                  padding: const EdgeInsets.only(bottom: 1),
                  child: Text(label, style: SimpleText.buttonPrimary),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// Square gray icon button, the compact sibling of [SimpleGhostButton].
class SimpleIconGhostButton extends StatelessWidget {
  final IconData icon;
  final VoidCallback? onTap;
  final bool filled;

  const SimpleIconGhostButton({
    required this.icon,
    this.onTap,
    this.filled = true,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    final enabled = onTap != null;
    return Material(
      color: filled ? (enabled ? SimpleColors.fill : SimpleColors.fillSoft) : Colors.transparent,
      borderRadius: BorderRadius.circular(8),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(8),
        child: SizedBox(
          width: filled ? 34 : 20,
          height: 34,
          // Borderless icons hug the right edge of the row so the icon column
          // lines up with the triangle markers of the other rows.
          child: Align(
            alignment: filled ? Alignment.center : Alignment.centerRight,
            child: Icon(icon, size: 17, color: enabled ? SimpleColors.textBody : const Color(0xFFC3C3C8)),
          ),
        ),
      ),
    );
  }
}

/// Rounded checkbox that matches the hairline language of the rows.
class SimpleCheck extends StatelessWidget {
  final bool value;
  final ValueChanged<bool>? onChanged;

  const SimpleCheck({
    required this.value,
    this.onChanged,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    final enabled = onChanged != null;
    final checked = value;
    return InkWell(
      onTap: enabled ? () => onChanged!(!value) : null,
      borderRadius: BorderRadius.circular(6),
      child: Padding(
        padding: const EdgeInsets.only(left: 3, top: 3, bottom: 3),
        child: Container(
          width: 18,
          height: 18,
          decoration: BoxDecoration(
            color: checked ? (enabled ? SimpleColors.primary : SimpleColors.primary.withValues(alpha: 0.4)) : Colors.white,
            borderRadius: BorderRadius.circular(5),
            border: Border.all(color: checked ? Colors.transparent : const Color(0xFFD3D3D8), width: 1.2),
          ),
          child: checked ? const Icon(Icons.check, size: 13, color: Colors.white) : null,
        ),
      ),
    );
  }
}

/// Bare iOS-like switch, no filled box around it.
class SimpleSwitch extends StatelessWidget {
  final bool value;
  final ValueChanged<bool>? onChanged;

  const SimpleSwitch({
    required this.value,
    this.onChanged,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: 38,
      height: 28,
      child: OverflowBox(
        maxWidth: 80,
        maxHeight: 60,
        child: Transform.scale(
          scale: 0.72,
          child: Switch(
            value: value,
            onChanged: onChanged,
            activeTrackColor: SimpleColors.primary,
            activeThumbColor: Colors.white,
            inactiveThumbColor: Colors.white,
            inactiveTrackColor: const Color(0xFFDCDCDE),
            trackOutlineColor: WidgetStateProperty.all(Colors.transparent),
            materialTapTargetSize: MaterialTapTargetSize.shrinkWrap,
            thumbColor: WidgetStateProperty.all(Colors.white),
          ),
        ),
      ),
    );
  }
}

/// Small gray box with centered hint text, used for empty states.
class SimpleEmptyBox extends StatelessWidget {
  final String text;
  final EdgeInsets padding;

  const SimpleEmptyBox({
    required this.text,
    this.padding = const EdgeInsets.symmetric(horizontal: 16, vertical: 18),
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    return SimpleHairlineFrame(
      child: Container(
        width: double.infinity,
        padding: padding,
        decoration: BoxDecoration(
          color: SimpleColors.fillSoft,
          borderRadius: BorderRadius.circular(10),
        ),
        child: Text(
          text,
          textAlign: TextAlign.center,
          style: SimpleText.rowDesc.copyWith(color: const Color(0xFF9A9AA0)),
        ),
      ),
    );
  }
}

/// Filled equilateral triangle marker with the apex pointing down, used by
/// every selectable / expandable row so the whole app shares one marker shape
/// and one size.
class SimpleTriangle extends StatelessWidget {
  /// Kept so existing call sites (`.right()`) still compile; every marker is
  /// drawn apex-down.
  final bool right;
  final Color color;

  const SimpleTriangle({this.right = false, this.color = const Color(0xFFA5A6AC), super.key});

  const SimpleTriangle.right() : right = true, color = const Color(0xFFA5A6AC);

  const SimpleTriangle.down() : right = false, color = const Color(0xFFA5A6AC);

  /// 等边三角形：边长 7.4，高 = 7.4 × √3/2 ≈ 6.4
  static const Size markerSize = Size(7.4, 6.4);

  @override
  Widget build(BuildContext context) {
    return CustomPaint(
      size: markerSize,
      painter: _TrianglePainter(color: color),
    );
  }
}

class _TrianglePainter extends CustomPainter {
  final Color color;

  _TrianglePainter({required this.color});

  @override
  void paint(Canvas canvas, Size size) {
    final w = size.width;
    final h = size.height;
    final path = Path()
      ..moveTo(w / 2, h)
      ..lineTo(0, 0)
      ..lineTo(w, 0)
      ..close();
    canvas.drawPath(
      path,
      Paint()
        ..color = color
        ..isAntiAlias = true,
    );
  }

  @override
  bool shouldRepaint(covariant _TrianglePainter oldDelegate) => oldDelegate.color != color;
}

/// Right-pointing triangle, the "opens something" marker.
class SimpleChevron extends StatelessWidget {
  const SimpleChevron({super.key});

  @override
  Widget build(BuildContext context) {
    return const Padding(padding: EdgeInsets.only(right: 2), child: SimpleTriangle.down());
  }
}

/// A row's value followed by the standard triangle marker.
///
/// The triangle lives in a fixed 10px slot pinned to the right edge, so every
/// row of a card ends on exactly the same vertical line whether it carries a
/// wide or narrow marker, and the value text sits 6px to the left of it.
class SimpleValueMarker extends StatelessWidget {
  final String? value;

  /// Expandable row (triangle pointing down) vs. a row that opens a page.
  final bool expandable;

  /// Width the value may occupy before it gets ellipsised.
  final double maxValueWidth;

  const SimpleValueMarker({
    this.value,
    this.expandable = true,
    this.maxValueWidth = 150,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        if (value != null) ...[
          ConstrainedBox(
            constraints: BoxConstraints(maxWidth: maxValueWidth),
            child: Text(
              value!,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              textAlign: TextAlign.right,
              style: SimpleText.rowTitle.copyWith(color: SimpleColors.text),
            ),
          ),
          const SizedBox(width: 5),
        ],
        SizedBox(
          width: 9,
          height: 10,
          child: Align(
            alignment: Alignment.centerRight,
            child: const SimpleTriangle.down(),
          ),
        ),
      ],
    );
  }
}

/// Editable value shown as plain text plus the triangle marker, no filled box.
class SimpleEditableValue extends StatelessWidget {
  final String value;
  final VoidCallback? onTap;

  const SimpleEditableValue({required this.value, this.onTap, super.key});

  @override
  Widget build(BuildContext context) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(6),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 6),
        child: SimpleValueMarker(value: value),
      ),
    );
  }
}

class SimpleDot extends StatelessWidget {
  final Color color;
  final double size;

  const SimpleDot({this.color = SimpleColors.green, this.size = 7, super.key});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(color: color, shape: BoxShape.circle),
    );
  }
}

/// Square outline icon used on device cards.
class SimpleDeviceIcon extends StatelessWidget {
  final IconData icon;

  const SimpleDeviceIcon({required this.icon, super.key});

  @override
  Widget build(BuildContext context) {
    return Icon(icon, size: 22, color: SimpleColors.primary);
  }
}
