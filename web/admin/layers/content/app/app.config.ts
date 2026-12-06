export default defineAppConfig({
  most: {
    navigation: {
      'content.recipes': {
        label: 'recipes.nav',
        description: 'recipes.navDescription',
        icon: 'i-lucide-chef-hat',
        to: '/w/:workspaceId/recipes',
        menu: 'workspace',
        order: 15,
        permission: { area: 'Content', action: 'View' },
      },
    },
    overview: {
      'content.recipes': {
        component: 'RecipeOverviewCard',
        order: 10,
        permission: { area: 'Content', action: 'View' },
      },
    },
  },
})
