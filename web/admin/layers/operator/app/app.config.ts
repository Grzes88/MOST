export default defineAppConfig({
  most: {
    navigation: {
      'operator.clients': {
        label: 'operator.nav.clients',
        icon: 'i-lucide-building-2',
        route: 'operator.workspaces',
        menu: 'operator',
        order: 10,
      },
      'operator.users': {
        label: 'operator.nav.users',
        icon: 'i-lucide-user-round-cog',
        route: 'operator.users',
        menu: 'operator',
        section: 'operator.nav.administration',
        order: 100,
      },
    },
  },
})
