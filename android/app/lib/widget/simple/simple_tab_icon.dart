import 'package:flutter/material.dart';

enum SimpleTabIconKind { receive, send, settings }

/// Hand-drawn line icons for the bottom tab bar, in the same 24×24 optical grid
/// and the same 1.9px monoline stroke as the desktop sidebar icons, so they read
/// as one set instead of three borrowed Material glyphs.
class SimpleTabIcon extends StatelessWidget {
  final SimpleTabIconKind kind;
  final Color color;
  final double size;

  const SimpleTabIcon({
    required this.kind,
    required this.color,
    this.size = 24,
    super.key,
  });

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: size,
      height: size,
      child: CustomPaint(
        painter: _TabIconPainter(kind: kind, color: color),
      ),
    );
  }
}

class _TabIconPainter extends CustomPainter {
  final SimpleTabIconKind kind;
  final Color color;

  _TabIconPainter({required this.kind, required this.color});

  @override
  void paint(Canvas canvas, Size size) {
    final scale = size.width / 24;
    canvas.scale(scale, scale);

    final paint = Paint()
      ..color = color
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1.8
      ..strokeCap = StrokeCap.round
      ..strokeJoin = StrokeJoin.round
      ..isAntiAlias = true;

    switch (kind) {
      case SimpleTabIconKind.receive:
        _drawReceive(canvas, paint);
        break;
      case SimpleTabIconKind.send:
        _drawSend(canvas, paint);
        break;
      case SimpleTabIconKind.settings:
        _drawSettings(canvas, paint);
        break;
    }
  }

  /// Download tray: a tray with rounded corners and an arrow dropping into it.
  void _drawReceive(Canvas canvas, Paint paint) {
    final tray = Path()
      ..moveTo(21, 15)
      ..lineTo(21, 19)
      ..arcToPoint(const Offset(19, 21), radius: const Radius.circular(2))
      ..lineTo(5, 21)
      ..arcToPoint(const Offset(3, 19), radius: const Radius.circular(2))
      ..lineTo(3, 15);
    canvas.drawPath(tray, paint);

    final chevron = Path()
      ..moveTo(8.2, 9.6)
      ..lineTo(12, 13.4)
      ..lineTo(15.8, 9.6);
    canvas.drawPath(chevron, paint);

    canvas.drawLine(const Offset(12, 3.6), const Offset(12, 13), paint);
  }

  /// Paper plane, outline plus the fold line, exactly like the desktop send icon.
  void _drawSend(Canvas canvas, Paint paint) {
    final plane = Path()
      ..moveTo(21.5, 2.5)
      ..lineTo(14.6, 21.5)
      ..lineTo(10.9, 13.1)
      ..lineTo(2.5, 9.4)
      ..close();
    canvas.drawPath(plane, paint);

    canvas.drawLine(const Offset(21.5, 2.5), const Offset(10.9, 13.1), paint);
  }

  /// Three sliders: rails with a hollow knob on each rail.
  void _drawSettings(Canvas canvas, Paint paint) {
    const knob = 2.2;
    const rails = [
      (y: 6.2, knobX: 9.0),
      (y: 12.0, knobX: 15.0),
      (y: 17.8, knobX: 9.0),
    ];
    for (final rail in rails) {
      canvas.drawLine(Offset(3, rail.y), Offset(rail.knobX - knob, rail.y), paint);
      canvas.drawLine(Offset(rail.knobX + knob, rail.y), Offset(20.8, rail.y), paint);
      canvas.drawCircle(Offset(rail.knobX, rail.y), knob, paint);
    }
  }

  @override
  bool shouldRepaint(covariant _TabIconPainter oldDelegate) {
    return oldDelegate.kind != kind || oldDelegate.color != color;
  }
}
