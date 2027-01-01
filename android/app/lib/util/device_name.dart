import 'dart:io';

import 'package:device_info_plus/device_info_plus.dart';

/// 默认设备名按机型来取：「厂商 型号」，例：Xiaomi 14、Pixel 8、HUAWEI Mate 60。
///
/// 拿不到型号时返回 null，调用方再退回随机别名。
Future<String?> deviceModelAlias() async {
  try {
    final plugin = DeviceInfoPlugin();
    String brand = '';
    String model = '';

    if (Platform.isAndroid) {
      final info = await plugin.androidInfo;
      brand = _brandName(info.manufacturer);
      model = info.model.trim();
    } else if (Platform.isIOS) {
      final info = await plugin.iosInfo;
      brand = 'iPhone';
      model = info.utsname.machine.trim();
    } else {
      return null;
    }

    if (model.isEmpty) return null;
    // 型号里已经带品牌（Pixel 8 / Xiaomi 14）就不重复加
    if (brand.isEmpty || model.toLowerCase().contains(brand.toLowerCase())) return _clip(model);
    return _clip('$brand $model');
  } catch (_) {
    return null;
  }
}

/// 厂商标识归一成常见写法
String _brandName(String raw) {
  final m = raw.trim().toLowerCase();
  switch (m) {
    case 'samsung':
      return 'Samsung';
    case 'xiaomi':
      return 'Xiaomi';
    case 'redmi':
      return 'Redmi';
    case 'google':
      return 'Google';
    case 'oneplus':
      return 'OnePlus';
    case 'oppo':
      return 'OPPO';
    case 'vivo':
      return 'vivo';
    case 'realme':
      return 'realme';
    case 'huawei':
      return 'HUAWEI';
    case 'honor':
      return 'HONOR';
    case 'motorola':
      return 'Motorola';
    case 'nothing':
      return 'Nothing';
    case 'sony':
      return 'Sony';
    case 'asus':
      return 'ASUS';
    case 'lenovo':
      return 'Lenovo';
    case 'meizu':
      return 'MEIZU';
    case 'zte':
      return 'ZTE';
    case 'nubia':
      return 'nubia';
    case 'infinix':
      return 'Infinix';
    case 'tecno':
      return 'TECNO';
    default:
      if (m.isEmpty) return '';
      return raw.trim()[0].toUpperCase() + raw.trim().substring(1);
  }
}

String _clip(String v) {
  final s = v.trim();
  return s.length <= 32 ? s : s.substring(0, 32).trim();
}
