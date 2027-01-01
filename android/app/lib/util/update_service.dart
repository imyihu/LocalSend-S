import 'dart:convert';
import 'dart:io';

import 'package:package_info_plus/package_info_plus.dart';
import 'package:path_provider/path_provider.dart';
import 'package:shared_preferences/shared_preferences.dart';

class AppUpdateInfo {
  const AppUpdateInfo({
    required this.tag,
    required this.version,
    required this.notes,
    required this.apkUrl,
    required this.apkSize,
  });

  final String tag;
  final String version;
  final String notes;
  final String apkUrl;
  final int apkSize;
}

/// 自动检查更新：读 GitHub 最新发行版，挑与当前安装包同包名类型的 arm64 安装包。
class UpdateService {
  static const String repoApi = 'https://api.github.com/repos/imyihu/localsend-simple/releases/latest';

  static const String _kAutoCheck = 'ls_auto_update_check';
  static const String _kSkipVersion = 'ls_skip_update_version';

  static Future<bool> autoCheckEnabled() async {
    final prefs = await SharedPreferences.getInstance();
    return prefs.getBool(_kAutoCheck) ?? true;
  }

  static Future<void> setAutoCheck(bool value) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setBool(_kAutoCheck, value);
    if (value) {
      await prefs.remove(_kSkipVersion);
    }
  }

  static Future<String?> skippedVersion() async {
    final prefs = await SharedPreferences.getInstance();
    return prefs.getString(_kSkipVersion);
  }

  static Future<void> skipVersion(String version) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(_kSkipVersion, version);
  }

  static Future<String> currentVersion() async {
    final info = await PackageInfo.fromPlatform();
    return info.version;
  }

  static List<int> _parts(String v) {
    var s = v.trim();
    if (s.startsWith('v') || s.startsWith('V')) s = s.substring(1);
    final cut = s.indexOf(RegExp(r'[-+ ]'));
    if (cut > 0) s = s.substring(0, cut);
    return s.split('.').map((e) => int.tryParse(e) ?? 0).toList();
  }

  /// 返回 1 / 0 / -1
  static int compareVersion(String a, String b) {
    final x = _parts(a);
    final y = _parts(b);
    final len = x.length > y.length ? x.length : y.length;
    for (var i = 0; i < len; i++) {
      final p = i < x.length ? x[i] : 0;
      final q = i < y.length ? y[i] : 0;
      if (p != q) return p < q ? -1 : 1;
    }
    return 0;
  }

  static Future<AppUpdateInfo?> check() async {
    final client = HttpClient()..connectionTimeout = const Duration(seconds: 15);
    try {
      final req = await client.getUrl(Uri.parse(repoApi));
      req.headers.set(HttpHeaders.userAgentHeader, 'LocalSendS-Android');
      req.headers.set(HttpHeaders.acceptHeader, 'application/vnd.github+json');
      final res = await req.close();
      if (res.statusCode != 200) {
        return null;
      }
      final body = await res.transform(utf8.decoder).join();
      final json = jsonDecode(body) as Map<String, dynamic>;
      final tag = (json['tag_name'] as String?) ?? '';
      if (tag.isEmpty) {
        return null;
      }
      final notes = (json['body'] as String?) ?? '';
      final coexist = (await PackageInfo.fromPlatform()).packageName.endsWith('.s');
      final assets = (json['assets'] as List?) ?? const [];
      var apkUrl = '';
      var apkSize = 0;
      for (final raw in assets) {
        final asset = raw as Map<String, dynamic>;
        final name = (asset['name'] as String?) ?? '';
        if (!name.endsWith('.apk') || !name.contains('arm64')) continue;
        final isCoexistAsset = name.contains('coexist');
        if (isCoexistAsset != coexist) continue;
        apkUrl = (asset['browser_download_url'] as String?) ?? '';
        apkSize = (asset['size'] as int?) ?? 0;
        break;
      }
      return AppUpdateInfo(
        tag: tag,
        version: tag.replaceFirst(RegExp('^[vV]'), ''),
        notes: notes,
        apkUrl: apkUrl,
        apkSize: apkSize,
      );
    } catch (_) {
      return null;
    } finally {
      client.close(force: true);
    }
  }

  /// 下载安装包到缓存目录，返回文件；进度回调 0..1
  static Future<File?> downloadApk(AppUpdateInfo info, {void Function(double)? onProgress}) async {
    final dir = await getTemporaryDirectory();
    final file = File('${dir.path}/localsend-s-${info.version}.apk');
    final client = HttpClient()..connectionTimeout = const Duration(seconds: 20);
    try {
      final req = await client.getUrl(Uri.parse(info.apkUrl));
      req.headers.set(HttpHeaders.userAgentHeader, 'LocalSendS-Android');
      final res = await req.close();
      if (res.statusCode != 200) {
        return null;
      }
      final total = info.apkSize > 0 ? info.apkSize : res.contentLength;
      final sink = file.openWrite();
      var received = 0;
      await for (final chunk in res) {
        sink.add(chunk);
        received += chunk.length;
        if (total > 0 && onProgress != null) {
          onProgress(received / total);
        }
      }
      await sink.flush();
      await sink.close();
      return file;
    } catch (_) {
      return null;
    } finally {
      client.close(force: true);
    }
  }

  /// GitHub 的 markdown 更新说明 -> 纯文本
  static String plainNotes(String md) {
    if (md.trim().isEmpty) return '';
    final out = <String>[];
    for (var line in md.replaceAll('\r\n', '\n').split('\n')) {
      line = line.trimRight();
      if (line.startsWith('|')) {
        final cell = line.replaceAll('|', '  ').replaceAll('---', '').trim();
        if (cell.isNotEmpty) out.add('  $cell');
        continue;
      }
      if (line.startsWith('```')) continue;
      var t = line.trimLeft();
      if (t.startsWith('- ') || t.startsWith('* ')) {
        t = '· ${t.substring(2)}';
      } else if (t.startsWith('### ')) {
        t = t.substring(4);
      } else if (t.startsWith('## ')) {
        t = t.substring(3);
      } else if (t.startsWith('# ')) {
        t = t.substring(2);
      }
      t = t.replaceAll('**', '').replaceAll('__', '').replaceAll('`', '');
      final link = RegExp(r'\[([^\]]+)\]\([^)]*\)');
      t = t.replaceAllMapped(link, (m) => m.group(1) ?? '');
      out.add(t);
    }
    return out.join('\n').trim();
  }
}
