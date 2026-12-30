import 'package:flutter/material.dart';
import 'package:localsend_isolates/model/device.dart';

extension DeviceTypeExt on DeviceType {
  IconData get icon {
    return switch (this) {
      DeviceType.mobile => Icons.smartphone,
      DeviceType.desktop => Icons.computer,
      DeviceType.web => Icons.language,
      DeviceType.headless => Icons.terminal,
      DeviceType.server => Icons.dns,
    };
  }

  /// Thin outline variant, matches the line icons used on the desktop version.
  IconData get outlineIcon {
    return switch (this) {
      DeviceType.mobile => Icons.smartphone_outlined,
      DeviceType.desktop => Icons.desktop_windows_outlined,
      DeviceType.web => Icons.language_outlined,
      DeviceType.headless => Icons.terminal_outlined,
      DeviceType.server => Icons.dns_outlined,
    };
  }
}
