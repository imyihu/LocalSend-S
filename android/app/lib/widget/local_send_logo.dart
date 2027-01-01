import 'package:flutter/material.dart';
import 'package:localsend_app/gen/assets.gen.dart';

class LocalSendLogo extends StatelessWidget {
  final bool withText;

  /// Size of the mark. Kept deliberately small: the logo is a signature at the
  /// bottom of the page, not a splash graphic.
  final double size;

  const LocalSendLogo({required this.withText, this.size = 64});

  @override
  Widget build(BuildContext context) {
    final logo = ColorFiltered(
      colorFilter: ColorFilter.mode(
        Theme.of(context).colorScheme.primary,
        BlendMode.srcATop,
      ),
      child: Assets.img.logo512.image(
        width: size,
        height: size,
      ),
    );

    if (withText) {
      return Column(
        children: [
          logo,
          const SizedBox(height: 8),
          Text(
            'LocalSend S',
            style: TextStyle(fontSize: size * 0.30, fontWeight: FontWeight.w600, letterSpacing: 0.2),
            textAlign: TextAlign.center,
          ),
        ],
      );
    } else {
      return logo;
    }
  }
}
