@{
    PackageName = 'ArtisanWorkshop'
    AppId = '4348910'
    PublishedFileId = '3844812991'
    ModId = 'artisan_workshop'
    ManifestPath = 'manifest.xml'
    ChangelogPath = '更新日志.txt'
    PublishRoot = '../publish/ArtisanWorkshop/prepared'
    BuildScript = 'build.ps1'
    GameManagedPath = 'D:\Program Files\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed'
    SteamAppManifestPath = 'D:\Program Files\Steam\steamapps\appmanifest_4348910.acf'
    PreflightScript = 'tools/Test-ReleaseInputs.ps1'
    AcceptanceTemplate = '发布验收.md'
    CandidateInputs = @(
        'src', 'resources', 'tools', 'build.ps1', 'manifest.xml',
        '更新日志.txt', '工坊介绍-zh.txt', '工坊介绍-EN.txt', '发布验收.md', '回归用例.md'
    )
    RequiredFiles = @(
        'packaging.tsv', 'grid-packing-templates.tsv', 'Books/workshop_guide.json',
        'changelog/zh-cn.txt', 'changelog/en-us.txt',
        'Localization/en.csv', 'Localization/zh-cn.csv', 'Localization/fr.csv', 'Localization/de.csv',
        'Localization/ja.csv', 'Localization/pl.csv', 'Localization/ru.csv', 'Localization/es.csv', 'Localization/ptBR.csv', 'lang/ptbr/workshop_guide.json'
    )
    DescriptionFiles = @('工坊介绍-zh.txt', '工坊介绍-EN.txt')
}
