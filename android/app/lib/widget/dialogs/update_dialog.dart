import 'dart:io';

import 'package:flutter/material.dart';
import 'package:localsend_app/util/update_service.dart';
import 'package:open_file/open_file.dart';
import 'package:url_launcher/url_launcher.dart';

/// 启动后调用：看有没有新版本，有就弹窗（自动检查可以在设置里关掉）
Future<void> checkForAppUpdate(BuildContext context) async {
  if (!await UpdateService.autoCheckEnabled()) return;
  final info = await UpdateService.check();
  if (info == null) return;
  final current = await UpdateService.currentVersion();
  if (UpdateService.compareVersion(info.version, current) <= 0) return;
  final skip = await UpdateService.skippedVersion();
  if (skip != null && UpdateService.compareVersion(info.version, skip) <= 0) return;
  if (!context.mounted) return;
  await showDialog<void>(
    context: context,
    barrierDismissible: false,
    builder: (_) => UpdateDialog(info: info, currentVersion: current),
  );
}

class UpdateDialog extends StatefulWidget {
  const UpdateDialog({super.key, required this.info, required this.currentVersion});

  final AppUpdateInfo info;
  final String currentVersion;

  @override
  State<UpdateDialog> createState() => _UpdateDialogState();
}

class _UpdateDialogState extends State<UpdateDialog> {
  bool _downloading = false;
  double _progress = 0;
  String? _status;
  String? _error;
  File? _file;
  bool _installing = false;

  Future<void> _startDownload() async {
    if (widget.info.apkUrl.isEmpty) {
      // 没有可下载的包：直接去发行页
      await launchUrl(
        Uri.parse('https://github.com/imyihu/localsend-simple/releases/latest'),
        mode: LaunchMode.externalApplication,
      );
      return;
    }
    setState(() {
      _downloading = true;
      _progress = 0;
      _error = null;
      _status = '正在下载安装包…';
    });
    final file = await UpdateService.downloadApk(
      widget.info,
      onProgress: (p) {
        if (!mounted) return;
        setState(() {
          _progress = p;
          _status = '正在下载 ${(p * 100).toStringAsFixed(0)}%';
        });
      },
    );
    if (!mounted) return;
    if (file == null) {
      setState(() {
        _downloading = false;
        _error = '下载失败，请检查网络后重试';
        _status = null;
      });
      return;
    }
    setState(() {
      _downloading = false;
      _file = file;
      _status = '已下载完成，点「安装」继续';
    });
    await _install(file);
  }

  Future<void> _install(File file) async {
    setState(() {
      _installing = true;
    });
    final result = await OpenFile.open(file.path);
    if (!mounted) return;
    setState(() {
      _installing = false;
      _status = result.type == ResultType.done ? '已打开安装界面，按系统提示安装' : '无法打开安装包：${result.message}';
    });
  }

  @override
  Widget build(BuildContext context) {
    final notes = UpdateService.plainNotes(widget.info.notes);
    return AlertDialog(
      title: Text('发现新版本 ${widget.info.version}', style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w600)),
      content: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            '当前版本 ${widget.currentVersion}',
            style: TextStyle(fontSize: 12, color: Theme.of(context).colorScheme.onSurface.withOpacity(0.55)),
          ),
          const SizedBox(height: 10),
          ConstrainedBox(
            constraints: const BoxConstraints(maxHeight: 300),
            child: SingleChildScrollView(
              child: Text(
                notes.isEmpty ? '（这次发行版没有写更新说明）' : notes,
                style: const TextStyle(fontSize: 13, height: 1.55),
              ),
            ),
          ),
          if (_downloading) ...[
            const SizedBox(height: 14),
            LinearProgressIndicator(value: _progress > 0 ? _progress : null),
          ],
          if (_status != null) ...[
            const SizedBox(height: 10),
            Text(_status!, style: const TextStyle(fontSize: 12)),
          ],
          if (_error != null) ...[
            const SizedBox(height: 8),
            Text(_error!, style: const TextStyle(fontSize: 12, color: Colors.redAccent)),
          ],
        ],
      ),
      actions: [
        TextButton(
          onPressed: () async {
            await UpdateService.skipVersion(widget.info.version);
            if (context.mounted) Navigator.of(context).pop();
          },
          child: const Text('不再提醒'),
        ),
        TextButton(
          onPressed: () => Navigator.of(context).pop(),
          child: const Text('下次提醒'),
        ),
        FilledButton(
          onPressed: _downloading
              ? null
              : () {
                  if (_file != null) {
                    _install(_file!);
                  } else {
                    _startDownload();
                  }
                },
          child: Text(_file != null ? (_installing ? '安装中…' : '安装') : '立即更新'),
        ),
      ],
    );
  }
}
