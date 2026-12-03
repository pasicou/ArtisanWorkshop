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
    RequiredFiles = @(
        'packaging.tsv', 'grid-packing-templates.tsv', 'Books/workshop_guide.json',
        'Localization/en.csv', 'Localization/zh-cn.csv', 'Localization/fr.csv', 'Localization/de.csv',
        'Localization/ja.csv', 'Localization/pl.csv', 'Localization/ru.csv', 'Localization/es.csv'
    )
    DescriptionFiles = @('工坊介绍-zh.txt', '工坊介绍-EN.txt')
}
