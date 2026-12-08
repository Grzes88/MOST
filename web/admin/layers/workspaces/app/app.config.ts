export default defineAppConfig({
  most: {
    navigation: {
      'workspaces.overview': {
        label: 'workspace.nav.overview',
        icon: 'i-lucide-layout-dashboard',
        route: 'workspace.overview',
        menu: 'workspace',
        order: 10,
        exact: true,
      },
      'workspaces.members': {
        label: 'members.nav',
        description: 'members.navDescription',
        icon: 'i-lucide-users',
        route: 'workspace.members',
        menu: 'workspace',
        order: 20,
        permission: { area: 'Members', action: 'View' },
      },
    },
  },
})
