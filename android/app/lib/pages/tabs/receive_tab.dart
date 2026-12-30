import 'package:flutter/material.dart';
import 'package:localsend_app/gen/strings.g.dart';
import 'package:localsend_app/pages/home_page_controller.dart';
import 'package:localsend_app/pages/receive_history_page.dart';
import 'package:localsend_app/pages/troubleshoot_page.dart';
import 'package:localsend_app/pages/web_share_page.dart';
import 'package:localsend_app/provider/local_ip_provider.dart';
import 'package:localsend_app/provider/network/server/server_provider.dart';
import 'package:localsend_app/provider/settings_provider.dart';
import 'package:localsend_app/util/native/pick_directory_path.dart';
import 'package:localsend_app/util/native/platform_check.dart';
import 'package:localsend_app/util/ip_helper.dart';
import 'package:localsend_app/widget/column_list_view.dart';
import 'package:localsend_app/widget/responsive_list_view.dart';
import 'package:localsend_app/widget/simple/simple_ui.dart';
import 'package:refena_flutter/addons.dart';
import 'package:refena_flutter/refena_flutter.dart';
import 'package:routerino/routerino.dart';

class ReceiveTab extends StatefulWidget {
  const ReceiveTab();

  @override
  State<ReceiveTab> createState() => _ReceiveTabState();
}

class _ReceiveTabState extends State<ReceiveTab> {
  Future<void> _changeDestination() async {
    final current = context.ref.read(settingsProvider).destination;
    if (current != null) {
      await context.ref.notifier(settingsProvider).setDestination(null);
      return;
    }
    final directory = await pickDirectoryPath();
    if (directory != null && mounted) {
      await context.ref.notifier(settingsProvider).setDestination(directory);
    }
  }

  @override
  Widget build(BuildContext context) {
    final alias = context.watch(settingsProvider.select((s) => s.alias));
    final destination = context.watch(settingsProvider.select((s) => s.destination));
    final quickSave = context.watch(settingsProvider.select((s) => s.quickSave));
    final serverState = context.watch(serverProvider);
    final localIps = context.watch(localIpProvider.select((s) => s.localIps));

    final online = serverState != null;
    final ipLabel = online ? localIps.map((ip) => ip).toSet().join('  ') : '离线';

    return Center(
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: ResponsiveListView.defaultMaxWidth),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(kPagePaddingH, 24, kPagePaddingH, 24),
          child: ColumnListView(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              SimplePageHeader(
                title: t.receiveTab.title,
                titleTrailing: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    SimpleDot(color: online ? SimpleColors.green : const Color(0xFFC9C9CE)),
                    const SizedBox(width: 6),
                    Text(
                      online ? '接收服务已开启' : '接收服务已关闭',
                      style: SimpleText.pageSubtitle,
                    ),
                  ],
                ),
                subtitle: '保持开启，附近的设备随时可以发文件给你',
                trailing: IconButton(
                  onPressed: () async => await context.push(() => const ReceiveHistoryPage()),
                  icon: const Icon(Icons.history, size: 21, color: Color(0xFF6E6E74)),
                  visualDensity: VisualDensity.compact,
                  tooltip: t.receiveHistoryPage.title,
                ),
              ),
              SimpleSectionCard(
                rows: [
                  SimpleRow(
                    title: alias,
                    titleStyle: SimpleText.rowTitle.copyWith(fontWeight: FontWeight.w600),
                    trailing: online
                        ? ConstrainedBox(
                            constraints: const BoxConstraints(maxWidth: 150),
                            child: Text(
                              ipLabel,
                              style: SimpleText.rowDesc,
                              overflow: TextOverflow.ellipsis,
                              textAlign: TextAlign.right,
                            ),
                          )
                        : null,
                  ),
                  if (checkPlatformWithFileSystem())
                    SimpleRow(
                      title: '保存到',
                      description: destination ?? '默认下载目录',
                      trailing: SimpleGhostButton(
                        label: destination == null ? '更改' : '恢复默认',
                        onTap: _changeDestination,
                      ),
                    ),
                  SimpleRow(
                    title: '快速保存',
                    description: '收到文件时不询问，直接保存',
                    trailing: SimpleSwitch(
                      value: quickSave,
                      onChanged: (value) async => await context.ref.notifier(settingsProvider).setQuickSave(value),
                    ),
                  ),
                  SimpleRow(
                    title: t.receiveTab.link,
                    description: '在浏览器里打开链接即可互传',
                    trailing: const SimpleChevron(),
                    onTap: () async => await context.global.dispatchAsync(NavigateAction.push(const WebSharePage())),
                  ),
                ],
              ),
              const SizedBox(height: 12),
              SimpleCard(
                padding: const EdgeInsets.all(16),
                onTap: () async => await context.push(() => const TroubleshootPage()),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text('没反应？', style: SimpleText.cardTitle),
                    const SizedBox(height: 6),
                    Text(
                      '请把两台设备连到同一个 Wi-Fi，并允许 LocalSend 通过防火墙。',
                      style: SimpleText.rowDesc,
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
